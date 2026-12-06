// Edição segura de arquivos: criação, faixa de linhas, backup atômico e diff unificado.
using System.Text.Json;
using Contracts.Constants;
using Core.Abstractions;
using Core.Policies;

namespace Infrastructure.Tools;

public sealed class EditFileTool(WorkspaceSandboxPolicy sandbox) : IAgentTool
{
    public string Name => Constants.Tools.EditFileName;

    public ToolRisk Risk => ToolRisk.Write;

    public string Description => Constants.Json.EditFileDescription;

    public string ParametersSchema => Constants.Json.EditFileSchema;

    public bool CanHandle(string input) =>
        Constants.Tools.EditPrefixes.Any(prefix =>
            input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        var trimmed = input.Trim();
        var arguments = trimmed.StartsWith(Constants.Json.ObjectStart)
            ? trimmed
            : ToolInput.Argument(input);
        return (await ExecuteResultAsync(arguments, cancellationToken)).DisplayText;
    }

    public async Task<ToolExecutionResult> ExecuteResultAsync(
        string arguments,
        CancellationToken cancellationToken = default)
    {
        var trimmed = arguments.Trim();
        var json = trimmed.StartsWith(Constants.Json.ObjectStart)
            ? trimmed
            : ToJson(trimmed);
        if (json is null)
        {
            return ToolExecutionResult.Failure(Constants.Messages.EditFormat);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.InvalidJsonArgumentsTemplate,
                Constants.Json.Path));
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty(Constants.Json.Path, out var pathElement) ||
                pathElement.ValueKind != JsonValueKind.String)
            {
                return ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.MissingFieldTemplate,
                    Constants.Json.Path));
            }

            var requestedPath = pathElement.GetString() ?? string.Empty;
            if (requestedPath.Length == 0)
            {
                return ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.EmptyFieldTemplate,
                    Constants.Json.Path));
            }

            string path;
            try
            {
                path = sandbox.ResolvePath(requestedPath);
            }
            catch (UnauthorizedAccessException ex)
            {
                return ToolExecutionResult.Failure(ex.Message);
            }

            var operation = ReadString(root, Constants.Json.Operation)
                ?? Constants.Tools.ReplaceTextOperation;
            var overwrite = ReadBool(root, Constants.Json.Overwrite, false);

            return operation switch
            {
                Constants.Tools.CreateFileOperation => await CreateAsync(
                    root, path, requestedPath, overwrite, cancellationToken),
                Constants.Tools.ReplaceLinesOperation => await ReplaceLinesAsync(
                    root, path, requestedPath, cancellationToken),
                Constants.Tools.ReplaceTextOperation => await ReplaceTextAsync(
                    root, path, requestedPath, cancellationToken),
                _ => ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.UnknownOperationTemplate,
                    operation))
            };
        }
    }

    private async Task<ToolExecutionResult> CreateAsync(
        JsonElement root,
        string path,
        string requestedPath,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        var content = ReadString(root, Constants.Json.Content);
        if (content is null)
        {
            return ToolExecutionResult.Failure(Constants.Messages.MissingFileContent);
        }

        if (File.Exists(path) && !overwrite)
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.FileAlreadyExistsTemplate,
                requestedPath));
        }

        var parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
        {
            if (!sandbox.IsAllowed(parent))
            {
                return ToolExecutionResult.Failure(string.Format(
                    Constants.Messages.PathOutsideWorkspaceTemplate,
                    requestedPath));
            }

            Directory.CreateDirectory(parent);
        }

        var original = File.Exists(path)
            ? await File.ReadAllTextAsync(path, cancellationToken)
            : string.Empty;

        return await CommitAsync(
            path,
            original,
            content,
            overwrite,
            string.Format(Constants.Messages.FileCreatedTemplate, Path.GetFileName(path)),
            cancellationToken);
    }

    private async Task<ToolExecutionResult> ReplaceLinesAsync(
        JsonElement root,
        string path,
        string requestedPath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.FileNotFoundTemplate,
                requestedPath));
        }

        var newContent = ReadString(root, Constants.Json.NewContent);
        if (newContent is null)
        {
            return ToolExecutionResult.Failure(Constants.Messages.MissingNewContent);
        }

        var original = await File.ReadAllTextAsync(path, cancellationToken);
        if (original.Length == 0)
        {
            return ToolExecutionResult.Failure(Constants.Messages.EmptyFileForLines);
        }

        var lines = (await File.ReadAllLinesAsync(path, cancellationToken)).ToList();
        var start = ReadInt(root, Constants.Json.StartLine, 0);
        var end = ReadInt(root, Constants.Json.EndLine, 0);

        if (start < Constants.Limits.MinimumLineNumber || end < start)
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.InvalidLineRangeTemplate,
                start,
                end));
        }

        if (end > lines.Count)
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.LineOutOfRangeTemplate,
                start,
                end,
                lines.Count));
        }

        var replacement = SplitLines(newContent);
        var updatedLines = lines
            .Take(start - Constants.Limits.MinimumLineNumber)
            .Concat(replacement)
            .Concat(lines.Skip(end))
            .ToList();
        var trailing = EndsWithNewLine(original);
        var updated = string.Join(Environment.NewLine, updatedLines) +
                      (trailing && updatedLines.Count > 0 ? Environment.NewLine : string.Empty);

        return await CommitAsync(
            path,
            original,
            updated,
            overwrite: true,
            string.Format(Constants.Messages.FileUpdatedTemplate, Path.GetFileName(path)),
            cancellationToken);
    }

    private async Task<ToolExecutionResult> ReplaceTextAsync(
        JsonElement root,
        string path,
        string requestedPath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.FileNotFoundTemplate,
                requestedPath));
        }

        var oldText = ReadString(root, Constants.Json.OldText);
        var newText = ReadString(root, Constants.Json.NewText);
        if (oldText is null || newText is null)
        {
            return ToolExecutionResult.Failure(Constants.Messages.MissingReplaceText);
        }

        if (oldText.Length == 0)
        {
            return ToolExecutionResult.Failure(Constants.Messages.EmptyOldText);
        }

        var original = await File.ReadAllTextAsync(path, cancellationToken);
        var occurrences = CountOccurrences(original, oldText);
        if (occurrences != Constants.Limits.ExpectedSingleOccurrence)
        {
            return ToolExecutionResult.Failure(string.Format(
                Constants.Messages.OldTextOccurrencesTemplate,
                occurrences,
                Constants.Limits.ExpectedSingleOccurrence));
        }

        var updated = original.Replace(oldText, newText, StringComparison.Ordinal);
        return await CommitAsync(
            path,
            original,
            updated,
            overwrite: true,
            string.Format(Constants.Messages.FileUpdatedTemplate, Path.GetFileName(path)),
            cancellationToken);
    }

    private async Task<ToolExecutionResult> CommitAsync(
        string path,
        string original,
        string updated,
        bool overwrite,
        string success,
        CancellationToken cancellationToken)
    {
        var token = Guid.NewGuid().ToString(Constants.Formats.GuidN);
        var temporary = path + Constants.Paths.TemporarySuffix + token;
        var backup = path + Constants.Paths.BackupSuffix + token;
        var hadOriginal = File.Exists(path);
        var backupWritten = false;

        try
        {
            if (hadOriginal)
            {
                await File.WriteAllTextAsync(backup, original, cancellationToken);
                backupWritten = true;
            }

            await File.WriteAllTextAsync(temporary, updated, cancellationToken);
            File.Move(temporary, path, overwrite);

            if (backupWritten)
            {
                File.Delete(backup);
            }

            var diff = UnifiedDiff.Build(DisplayPath(path), original, updated);
            return ToolExecutionResult.Success(success + Environment.NewLine + diff);
        }
        catch
        {
            if (backupWritten)
            {
                File.Copy(backup, path, overwrite: true);
            }

            if (File.Exists(backup))
            {
                File.Delete(backup);
            }

            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }

            throw;
        }
    }

    private string DisplayPath(string path) =>
        Path.GetRelativePath(sandbox.Root, path)
            .Replace(Constants.Paths.WindowsSeparator, Constants.Paths.UnixSeparator);

    private static string? ToJson(string input)
    {
        var pipe = input.IndexOf(Constants.Protocol.PipeSeparator, StringComparison.Ordinal);
        if (pipe < 0)
        {
            return null;
        }

        var path = input[..pipe].Trim();
        var rest = input[(pipe + Constants.Protocol.PipeSeparator.Length)..].Trim();
        var arrow = rest.IndexOf(Constants.Protocol.EditArrow, StringComparison.Ordinal);
        if (arrow < 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [Constants.Json.Path] = path,
            [Constants.Json.Operation] = Constants.Tools.ReplaceTextOperation,
            [Constants.Json.OldText] = rest[..arrow].Trim(),
            [Constants.Json.NewText] = rest[(arrow + Constants.Protocol.EditArrow.Length)..].Trim()
        });
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int ReadInt(JsonElement root, string name, int fallback) =>
        root.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out var number)
            ? number
            : fallback;

    private static bool ReadBool(JsonElement root, string name, bool fallback) =>
        root.TryGetProperty(name, out var value) &&
        value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : fallback;

    private static IReadOnlyList<string> SplitLines(string text)
    {
        if (text.Length == 0)
        {
            return [];
        }

        var crlf = string.Concat(Constants.Protocol.CarriageReturn, Constants.Protocol.LineFeed);
        var lineFeed = Constants.Protocol.LineFeed.ToString();
        return text.Replace(crlf, lineFeed)
            .TrimEnd(Constants.Protocol.LineFeed)
            .Split(Constants.Protocol.LineFeed);
    }

    private static bool EndsWithNewLine(string text) =>
        text.Length > 0 &&
        (text.EndsWith(Constants.Protocol.LineFeed) ||
         text.EndsWith(Constants.Protocol.CarriageReturn));

    private static int CountOccurrences(string source, string value)
    {
        var count = 0;
        var index = 0;

        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}




