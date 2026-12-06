// Cálculo de tokens, janela de contexto e compactação determinística do histórico.
// Não chama o modelo: a compactação é local, previsível e auditável.
using Contracts.Constants;
using Contracts.Models;
using Core.Abstractions;

namespace Core.Engine;

public sealed record AgentSettings(
    string SystemPrompt,
    int ContextWindowTokens,
    int MaxHistoryMessages);

public sealed class ContextBudgetManager
{
    private readonly AgentSettings _settings;
    private double _calibrationRatio = 1.0;
    private int _calibrationSamples;
    private int _responseReserveTokens;
    private int _effectiveLimit;

    public ContextBudgetManager(AgentSettings settings)
    {
        _settings = settings;
        _effectiveLimit = Math.Max(Constants.Limits.MinimumContextLimit, settings.ContextWindowTokens);
    }

    public AgentSettings Settings => _settings;

    // Limite efetivo: detectado via /api/show quando disponível, configurado como fallback.
    public int EffectiveLimit => _effectiveLimit;

    public int EstimateTokens(string text) =>
        Math.Max(Constants.Limits.MinimumTokenEstimate, text.Length / Constants.Limits.CharsPerToken);

    public void SetModelContextLimit(int? contextTokens)
    {
        if (contextTokens is not { } value ||
            value < Constants.Limits.MinimumModelContextTokens ||
            value > Constants.Limits.MaximumModelContextTokens)
        {
            return;
        }

        _effectiveLimit = value;
    }

    // O contador real do Ollama corrige a heurística; o fator é suavizado para
    // não oscilar com respostas atípicas. eval_count reserva espaço para a próxima resposta.
    public void ObserveActualUsage(int promptTokens, int evalTokens, int estimatedPromptTokens)
    {
        if (promptTokens <= 0 || estimatedPromptTokens <= 0) return;

        var observed = Math.Clamp(
            (double)promptTokens / estimatedPromptTokens,
            Constants.Limits.MinCalibrationRatio,
            Constants.Limits.MaxCalibrationRatio);

        _calibrationRatio = _calibrationSamples == 0
            ? observed
            : Smooth(_calibrationRatio, observed);
        _calibrationSamples += 1;

        if (evalTokens <= 0) return;

        var reserve = Math.Min(_effectiveLimit * Constants.Limits.MaxResponseReserveRatio, evalTokens);
        _responseReserveTokens = _responseReserveTokens == 0
            ? (int)reserve
            : (int)Smooth(_responseReserveTokens, reserve);
    }

    // Estimativa da requisição completa, incluindo papéis, tool calls e schemas.
    public int EstimateTokens(
        IReadOnlyList<LlmMessage> messages,
        IReadOnlyList<LlmToolDefinition> tools)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(tools);

        var length = messages.Sum(message =>
            message.Role.Length +
            message.Content.Length +
            (message.ToolCallId?.Length ?? 0) +
            (message.ToolCalls?.Sum(call =>
                call.Name.Length +
                call.ArgumentsJson.Length +
                (call.Id?.Length ?? 0)) ?? 0));

        length += tools.Sum(tool =>
            tool.Name.Length + tool.Description.Length + tool.ParametersSchema.Length);

        return Math.Max(
            Constants.Limits.MinimumTokenEstimate,
            (int)Math.Ceiling((double)length / Constants.Limits.CharsPerToken * _calibrationRatio));
    }

    public ContextUsage Measure(IReadOnlyList<LegacySessionMessage> history, string incoming)
    {
        var used = EstimateCalibrated(Settings.SystemPrompt) +
                   EstimateCalibrated(incoming) +
                   history.Sum(message => EstimateCalibrated(FullText(message))) +
                   _responseReserveTokens;

        var limit = EffectiveLimit;
        return new ContextUsage(
            used,
            limit,
            Math.Min(Constants.Limits.MaxPercent, used * Constants.Limits.MaxPercent / limit));
    }

    // Remove blocos de turno inteiros até caber no limite e no teto de mensagens.
    // Um bloco começa em "user" e inclui toda a sequência assistant/tool seguinte.
    public List<LegacySessionMessage> Compact(IReadOnlyList<LegacySessionMessage> history, string incoming)
    {
        var blocks = NormalizeBlocks(history);
        var limit = EffectiveLimit;

        while (blocks.Count > 1 && Measure(Flatten(blocks), incoming).Used > limit)
        {
            blocks.RemoveAt(0);
        }

        var maximum = Math.Max(Constants.Limits.MinimumHistoryMessages, Settings.MaxHistoryMessages);
        while (blocks.Count > 1 && Flatten(blocks).Count > maximum)
        {
            blocks.RemoveAt(0);
        }

        return Flatten(blocks);
    }

    private int EstimateCalibrated(string text) =>
        Math.Max(
            Constants.Limits.MinimumTokenEstimate,
            (int)Math.Ceiling((double)EstimateTokens(text) * _calibrationRatio));

    private static double Smooth(double current, double observed) =>
        current + (observed - current) * Constants.Limits.CalibrationSmoothing;

    private static string FullText(LegacySessionMessage message) =>
        message.ToolCalls is null
            ? message.Text
            : message.Text + string.Concat(message.ToolCalls.Select(call =>
                call.Name + call.ArgumentsJson + call.Id));

    private static List<List<LegacySessionMessage>> NormalizeBlocks(IReadOnlyList<LegacySessionMessage> history)
    {
        var blocks = new List<List<LegacySessionMessage>>();
        List<LegacySessionMessage>? current = null;

        foreach (var message in history)
        {
            if (message.Role == Constants.Roles.User || current is null)
            {
                current = [];
                blocks.Add(current);
            }

            current.Add(message);
        }

        return blocks
            .Select(NormalizeBlock)
            .Where(block => block.Count > 0)
            .ToList();
    }

    private static List<LegacySessionMessage> NormalizeBlock(IReadOnlyList<LegacySessionMessage> block)
    {
        var pending = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<LegacySessionMessage>(block.Count);

        foreach (var message in block)
        {
            if (message.Role == Constants.Roles.Tool)
            {
                var id = message.ToolCallId;
                if (string.IsNullOrEmpty(id) || !pending.Remove(id))
                {
                    continue;
                }

                kept.Add(message);
                continue;
            }

            if (message.Role == Constants.Roles.Assistant && message.ToolCalls is not null)
            {
                var valid = message.ToolCalls
                    .Where(call => !string.IsNullOrEmpty(call.Id) && pending.Add(call.Id))
                    .ToList();

                kept.Add(valid.Count == 0
                    ? message with { ToolCalls = null }
                    : message with { ToolCalls = valid });
                continue;
            }

            kept.Add(message);
        }

        return kept
            .Select(message =>
            {
                if (message.ToolCalls is null) return message;

                var valid = message.ToolCalls
                    .Where(call => !string.IsNullOrEmpty(call.Id) && !pending.Contains(call.Id))
                    .ToList();

                return valid.Count == 0
                    ? message with { ToolCalls = null }
                    : message with { ToolCalls = valid };
            })
            .ToList();
    }

    private static List<LegacySessionMessage> Flatten(IReadOnlyList<List<LegacySessionMessage>> blocks)
    {
        var messages = new List<LegacySessionMessage>();
        foreach (var block in blocks)
        {
            messages.AddRange(block);
        }

        return messages;
    }

    public string BuildPrompt(string input, IReadOnlyList<LegacySessionMessage> history)
    {
        var prompt = new System.Text.StringBuilder();

        prompt.AppendLine(Settings.SystemPrompt);
        prompt.AppendLine();
        prompt.AppendLine(Constants.Prompt.ConversationHeader);
        prompt.AppendLine(Constants.Prompt.ConversationOpenTag);

        foreach (var message in history)
        {
            prompt.AppendLine(string.Format(Constants.Prompt.MessageTemplate, message.Role, message.Text));
        }

        prompt.AppendLine(Constants.Prompt.ConversationCloseTag);
        prompt.AppendLine();
        prompt.AppendLine(Constants.Prompt.UserInstruction);
        prompt.AppendLine(Constants.Prompt.UserInputOpenTag);
        prompt.AppendLine(input);
        prompt.AppendLine(Constants.Prompt.UserInputCloseTag);
        prompt.AppendLine();
        prompt.Append(Constants.Prompt.AssistantPrefix);

        return prompt.ToString();
    }
}




