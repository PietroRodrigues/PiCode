// Leitura paginada por linha com limite de bytes e validação de sandbox.
using System.Text;
using System.Text.Json;
using Contracts.Constants;
using Core.Abstractions;
using Core.Policies;
using Infrastructure.Options;

namespace Infrastructure.Tools;

public sealed class ReadFileTool(
    WorkspaceSandboxPolicy sandbox,
    ToolSettings settings) : IAgentTool
{
    public string Name => Constants.Tools.ReadFileName;

    public ToolRisk Risk => ToolRisk.ReadOnly;

    public string Description => Constants.Json.ReadFileDescription;

    public ToolRisk RiskLevel => ToolRisk.ReadOnly;

    public string ParametersSchema => Constants.Json.ReadFileSchema;

    public bool CanHandle(string input) =>
        Constants.Tools.ReadPrefixes.Any(prefix =>
            input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    // Caminho legado: mantém compatibilidade com prompts do tipo "leia arquivo.txt 0 20".
    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        if (input.TrimStart().StartsWith(Constants.Json.ObjectStart))
        {
            var result = await ExecuteResultAsync(input, cancellationToken);
            return result.DisplayText;
        }

        var tokens = ToolInput.Tokens(ToolInput.Argument(input));
        if (tokens.Count == 0)
        {
            return Constants.Messages.MissingFilePath;
        }

        var arguments = JsonSerializer.Serialize(new
        {
            path = tokens[0],
            offset = tokens.Count > 1 && int.TryParse(tokens[1], out var parsedOffset)
                ? Math.Max(0, parsedOffset)
                : 0,
            limit = tokens.Count > 2 && int.TryParse(tokens[2], out var parsedLimit)
                ? Math.Clamp(
                    parsedLimit,
                    Constants.Limits.ReadFileMinLines,
                    Constants.Limits.ReadFileMaxLines)
                : Constants.Limits.ReadFileDefaultLines
        });

        var legacyResult = await ExecuteResultAsync(arguments, cancellationToken);
        return legacyResult.DisplayText;
    }

    public Task<ToolExecutionResult> ExecuteResultAsync(
        string arguments,
        CancellationToken cancellationToken = default)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(arguments);
        }
        catch (JsonException)
        {
            return Task.FromResult(ToolExecutionResult.Failure(string.Format(
                Constants.Messages.InvalidJsonArgumentsTemplate,
                Constants.Json.Path)));
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty(Constants.Json.Path, out var pathElement) ||
                pathElement.ValueKind != JsonValueKind.String)
            {
                return Task.FromResult(ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.MissingFieldTemplate,
                    Constants.Json.Path)));
            }

            var requestedPath = pathElement.GetString() ?? string.Empty;
            if (requestedPath.Length == 0)
            {
                return Task.FromResult(ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.EmptyFieldTemplate,
                    Constants.Json.Path)));
            }

            string path;
            try
            {
                path = sandbox.ResolvePath(requestedPath);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Task.FromResult(ToolExecutionResult.Failure(ex.Message));
            }

            if (Directory.Exists(path))
            {
                return Task.FromResult(ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.DirectoryInsteadOfFileTemplate,
                    requestedPath)));
            }

            if (!File.Exists(path))
            {
                return Task.FromResult(ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.FileNotFoundTemplate,
                    requestedPath)));
            }

            var offset = ReadInt(root, Constants.Json.Offset, 0);
            var limit = ReadInt(root, Constants.Json.Limit, Constants.Limits.ReadFileDefaultLines);
            var maxBytes = ReadInt(root, Constants.Json.MaxBytes, settings.MaxReadBytes);

            offset = Math.Max(0, offset);
            limit = Math.Clamp(
                limit,
                Constants.Limits.ReadFileMinLines,
                Constants.Limits.ReadFileMaxLines);
            maxBytes = Math.Clamp(
                maxBytes,
                Constants.Limits.ReadFileMinBytes,
                Math.Max(Constants.Limits.ReadFileMinBytes, settings.MaxReadBytes));

            var output = new StringBuilder();
            var bytes = 0;
            var lineNumber = offset + 1;

            foreach (var line in File.ReadLines(path).Skip(offset).Take(limit))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var rendered = string.Format(
                    Constants.Messages.ReadFileLineTemplate,
                    lineNumber,
                    line,
                    Environment.NewLine);
                var size = Encoding.UTF8.GetByteCount(rendered);
                if (bytes + size > maxBytes)
                {
                    output.AppendLine(string.Format(Constants.Messages.ReadByteLimitTemplate, maxBytes));
                    break;
                }

                output.Append(rendered);
                bytes += size;
                lineNumber++;
            }

            return Task.FromResult(ToolExecutionResult.Success(output.ToString()));
        }
    }

    private static int ReadInt(JsonElement root, string name, int fallback) =>
        root.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number)
            ? number
            : fallback;
}




