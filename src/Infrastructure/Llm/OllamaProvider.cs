// Cliente HTTP resiliente do Ollama: resposta única, streaming NDJSON e tool calling,
// com timeout até o primeiro byte e cancelamento colaborativo no corpo.
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Contracts.Constants;
using Core.Abstractions;
using Infrastructure.Options;

namespace Infrastructure.Llm;

public sealed class OllamaProvider(
    HttpClient httpClient,
    OllamaSettings settings,
    ILogger<OllamaProvider> logger) : ILlmProvider
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ModelName => settings.Model;

    // /api/show devolve o num_ctx real do modelo em modelinfo.<arquitetura>.context_length.
    // Falha de consulta nunca derruba a aplicação: o limite configurado é o fallback.
    public async Task<int?> GetContextWindowAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CreateTimeout(cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, Constants.Endpoints.Show)
            {
                Content = JsonContent.Create(
                    new Dictionary<string, object?> { [Constants.Json.Model] = settings.Model },
                    options: Json)
            };

            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            if (!response.IsSuccessStatusCode) return null;

            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            using var document = JsonDocument.Parse(body);
            var contextLength = ReadContextLength(document.RootElement);
            if (contextLength is { } detected)
            {
                logger.LogInformation(
                    Constants.Messages.LogModelContextDetected,
                    settings.Model,
                    detected);
            }

            return contextLength;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            logger.LogWarning(ex, Constants.Messages.LogModelContextUnknown, settings.Model);
            return null;
        }
    }

    public async Task<string> SendAsync(string prompt, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        using var timeout = CreateTimeout(cancellationToken);
        using var response = await PostAsync(prompt, stream: false, timeout.Token);

        var body = await response.Content.ReadAsStringAsync(timeout.Token);
        EnsureSuccess(response, body);

        return OllamaResponseParser.Parse(body);
    }

    public async IAsyncEnumerable<LlmChunk> StreamAsync(
        string prompt,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        using var initial = CreateTimeout(cancellationToken);
        using var request = BuildRequest(prompt, stream: true);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                initial.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(Constants.Messages.OllamaTimeout);
        }
        catch (HttpRequestException ex)
        {
            throw ExplainConnectionFailure(ex);
        }

        using (response)
        {
            var body = string.Empty;
            if (!response.IsSuccessStatusCode)
            {
                body = await response.Content.ReadAsStringAsync(cancellationToken);
                EnsureSuccess(response, body);
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line) || !line.StartsWith(Constants.Json.ObjectStart))
                {
                    continue;
                }

                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;

                var text = root.TryGetProperty(Constants.Json.Response, out var textProperty)
                    ? textProperty.GetString() ?? string.Empty
                    : string.Empty;

                var done = root.TryGetProperty(Constants.Json.Done, out var doneProperty) &&
                           doneProperty.ValueKind == JsonValueKind.True;

                yield return new LlmChunk(
                    text,
                    done,
                    ReadInt(root, Constants.Json.PromptEvalCount),
                    ReadInt(root, Constants.Json.EvalCount));
            }
        }
    }

    public async IAsyncEnumerable<LlmResponseChunk> StreamAsync(
        IReadOnlyList<LlmMessage> messages,
        IReadOnlyList<LlmToolDefinition> tools,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(tools);

        using var initial = CreateTimeout(cancellationToken);
        using var request = BuildChatRequest(messages, tools);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                initial.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(Constants.Messages.OllamaTimeout);
        }
        catch (HttpRequestException ex)
        {
            throw ExplainConnectionFailure(ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                EnsureSuccess(response, body);
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            var seenToolCalls = new HashSet<string>(StringComparer.Ordinal);

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line) || !line.StartsWith(Constants.Json.ObjectStart))
                {
                    continue;
                }

                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var message = root.TryGetProperty(Constants.Json.Message, out var messageElement)
                    ? messageElement
                    : default;

                var done = root.TryGetProperty(Constants.Json.Done, out var doneProperty) &&
                           doneProperty.ValueKind == JsonValueKind.True;

                yield return new LlmResponseChunk(
                    ReadText(message),
                    done,
                    ReadToolCalls(message, seenToolCalls),
                    ReadInt(root, Constants.Json.PromptEvalCount),
                    ReadInt(root, Constants.Json.EvalCount));
            }
        }
    }

    private CancellationTokenSource CreateTimeout(CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(
            Math.Max(Constants.Timeouts.MinimumSeconds, settings.TimeoutSeconds)));
        return source;
    }

    private async Task<HttpResponseMessage> PostAsync(string prompt, bool stream, CancellationToken cancellationToken)
    {
        using var request = BuildRequest(prompt, stream);

        try
        {
            return await httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(Constants.Messages.OllamaTimeout);
        }
        catch (HttpRequestException ex)
        {
            throw ExplainConnectionFailure(ex);
        }
    }

    private HttpRequestMessage BuildRequest(string prompt, bool stream) =>
        new(HttpMethod.Post, Constants.Endpoints.Generate)
        {
            Content = JsonContent.Create(new
            {
                model = settings.Model,
                prompt,
                stream,
                think = false
            }, options: Json)
        };

    private HttpRequestMessage BuildChatRequest(
        IReadOnlyList<LlmMessage> messages,
        IReadOnlyList<LlmToolDefinition> tools) =>
        new(HttpMethod.Post, Constants.Endpoints.Chat)
        {
            Content = JsonContent.Create(new
            {
                model = settings.Model,
                stream = true,
                think = false,
                messages = messages.Select(BuildChatMessage).ToArray(),
                tools = tools.Select(BuildToolDefinition).ToArray()
            }, options: Json)
        };

    private static Dictionary<string, object?> BuildChatMessage(LlmMessage message)
    {
        var body = new Dictionary<string, object?>
        {
            [Constants.Json.Role] = message.Role,
            [Constants.Json.Content] = message.Content
        };

        if (message.ToolCallId is { Length: > 0 })
        {
            body[Constants.Json.ToolCallId] = message.ToolCallId;
        }

        if (message.ToolCalls is { Count: > 0 })
        {
            body[Constants.Json.ToolCalls] = message.ToolCalls.Select(call =>
            {
                var function = new Dictionary<string, object?>
                {
                    [Constants.Json.Name] = call.Name,
                    [Constants.Json.Arguments] = ParseElement(call.ArgumentsJson)
                };

                var item = new Dictionary<string, object?> { [Constants.Json.Function] = function };
                if (call.Id is { Length: > 0 })
                {
                    item[Constants.Json.Id] = call.Id;
                }

                return item;
            }).ToArray();
        }

        return body;
    }

    private static object BuildToolDefinition(LlmToolDefinition tool) => new
    {
        type = Constants.Json.Function,
        function = new
        {
            name = tool.Name,
            description = tool.Description,
            parameters = ParseElement(tool.ParametersSchema)
        }
    };

    private static JsonElement ParseElement(string? json)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                return document.RootElement.Clone();
            }
            catch (JsonException)
            {
                // Schema inválido não deve derrubar o turno.
            }
        }

        using var empty = JsonDocument.Parse(Constants.Json.EmptyObject);
        return empty.RootElement.Clone();
    }

    private static string ReadText(JsonElement message) =>
        message.ValueKind == JsonValueKind.Object &&
        message.TryGetProperty(Constants.Json.Content, out var content) &&
        content.ValueKind == JsonValueKind.String
            ? content.GetString() ?? string.Empty
            : string.Empty;

    private static IReadOnlyList<LlmToolCall> ReadToolCalls(
        JsonElement message,
        HashSet<string> seen)
    {
        if (message.ValueKind != JsonValueKind.Object ||
            !message.TryGetProperty(Constants.Json.ToolCalls, out var array) ||
            array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var calls = new List<LlmToolCall>();

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty(Constants.Json.Function, out var function))
            {
                continue;
            }

            var name = function.TryGetProperty(Constants.Json.Name, out var nameElement)
                ? nameElement.GetString() ?? string.Empty
                : string.Empty;
            if (name.Length == 0)
            {
                continue;
            }

            var arguments = function.TryGetProperty(Constants.Json.Arguments, out var argumentsElement)
                ? argumentsElement.ValueKind == JsonValueKind.String
                    ? argumentsElement.GetString() ?? Constants.Json.EmptyObject
                    : argumentsElement.GetRawText()
                : Constants.Json.EmptyObject;

            var id = item.TryGetProperty(Constants.Json.Id, out var idElement) ? idElement.GetString() : null;
            var key = $"{id ?? string.Empty}{Constants.Protocol.PipeSeparator}" +
                      $"{name}{Constants.Protocol.PipeSeparator}{arguments}";

            if (seen.Add(key))
            {
                calls.Add(new LlmToolCall(name, arguments, id));
            }
        }

        return calls;
    }

    private void EnsureSuccess(HttpResponseMessage response, string body)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        logger.LogError(Constants.Messages.LogOllamaStatus, (int)response.StatusCode, body);

        var hint = response.StatusCode == HttpStatusCode.NotFound &&
                   body.Contains(Constants.Json.NotFoundMarker, StringComparison.OrdinalIgnoreCase)
            ? string.Format(Constants.Messages.OllamaMissingModelHintTemplate, Constants.Env.PiModel)
            : string.Empty;

        throw new InvalidOperationException(string.Format(
            Constants.Messages.OllamaStatusErrorTemplate,
            (int)response.StatusCode,
            body,
            hint));
    }

    private InvalidOperationException ExplainConnectionFailure(HttpRequestException ex)
    {
        logger.LogError(ex, Constants.Messages.LogOllamaConnectionFailure, settings.BaseUrl);
        return new InvalidOperationException(
            string.Format(
                Constants.Messages.OllamaConnectionErrorTemplate,
                settings.BaseUrl,
                Constants.Endpoints.OllamaDownload,
                Constants.Env.OllamaBaseUrl),
            ex);
    }

    private static int? ReadInt(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt32(out var number)
            ? number
            : null;

    private static int? ReadContextLength(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(Constants.Json.ModelInfo, out var info) ||
            info.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var found = false;
        var best = 0;
        foreach (var property in info.EnumerateObject())
        {
            if (!property.Name.EndsWith(Constants.Json.ContextLengthSuffix, StringComparison.OrdinalIgnoreCase) ||
                !property.Value.TryGetInt32(out var value) ||
                value <= 0)
            {
                continue;
            }

            if (!found || value > best)
            {
                best = value;
                found = true;
            }
        }

        return found ? best : null;
    }
}




