// Estado resumido da sessão: identificação, histórico e uso da janela de contexto.
// Modelo legado (v1) — substituído por SessionMessageBase polimórfico em SessionMessage.cs.
using System.Text.Json.Serialization;
using Cst = Contracts.Constants.Constants;

namespace Contracts.Models;

public sealed record ContextUsage(int Used, int Limit, double Percent);

public sealed record SessionToolCall(
    [property: JsonPropertyName(Cst.Json.Id)] string Id,
    [property: JsonPropertyName(Cst.Json.Name)] string Name,
    [property: JsonPropertyName(Cst.Json.Arguments)] string ArgumentsJson);

/// <summary>Modelo de mensagem legado (v1) — mantido para compatibilidade.</summary>
public sealed record LegacySessionMessage(
    string Role,
    string Text,
    string Timestamp,
    [property: JsonPropertyName(Cst.Json.ToolCalls)] IReadOnlyList<SessionToolCall>? ToolCalls = null,
    [property: JsonPropertyName(Cst.Json.ToolCallId)] string? ToolCallId = null)
{
    public static LegacySessionMessage Create(
        string role,
        string text,
        IReadOnlyList<SessionToolCall>? toolCalls = null,
        string? toolCallId = null) =>
        new(role, text, DateTimeOffset.UtcNow.ToString(Cst.Formats.TimestampRoundtrip), toolCalls, toolCallId);
}

public sealed record SessionSnapshot(
    string Id,
    string Model,
    string Agent,
    string Cwd,
    string Branch,
    List<LegacySessionMessage> Messages,
    ContextUsage Context,
    string UpdatedAt)
{
    public static SessionSnapshot Create(
        string id,
        string model,
        string agent,
        string cwd,
        string branch,
        int limit = Cst.Defaults.ContextWindowTokens) =>
        new(
            id,
            model,
            agent,
            cwd,
            branch,
            [],
            new ContextUsage(0, limit, 0),
            DateTimeOffset.UtcNow.ToString(Cst.Formats.TimestampRoundtrip));
}






