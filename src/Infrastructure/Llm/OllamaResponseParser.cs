// Extrai o texto da resposta do Ollama, aceitando JSON único ou NDJSON.
using System.Text.Json;
using Contracts.Constants;

namespace Infrastructure.Llm;

public static class OllamaResponseParser
{
    public static string Parse(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new InvalidOperationException(Constants.Messages.EmptyOllamaResponse);
        }

        var sawResponse = false;

        foreach (var line in body.Split(Constants.Protocol.LineFeed,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!line.StartsWith(Constants.Json.ObjectStart))
            {
                continue;
            }

            using var document = JsonDocument.Parse(line);
            if (!document.RootElement.TryGetProperty(Constants.Json.Response, out var response))
            {
                continue;
            }

            sawResponse = true;
            var text = response.GetString() ?? string.Empty;
            if (text.Length > 0)
            {
                return text;
            }
        }

        if (sawResponse)
        {
            return string.Empty;
        }

        throw new InvalidOperationException(string.Format(
            Constants.Messages.OllamaResponseMissingFieldTemplate,
            Constants.Json.Response));
    }
}




