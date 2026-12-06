// Busca rápida em arquivos de texto, respeitando .gitignore e limites de tempo/resultado.
using Microsoft.Extensions.Logging;
using Contracts.Constants;
using Core.Abstractions;
using Core.Policies;
using Infrastructure.Options;

namespace Infrastructure.Tools;

public sealed class SearchCodeTool(
    WorkspaceSandboxPolicy sandbox,
    ToolSettings settings,
    ILogger<SearchCodeTool> logger) : IAgentTool
{
    private static readonly HashSet<string> IgnoredDirectories =
        new(Constants.Tools.IgnoredDirectories, StringComparer.OrdinalIgnoreCase);

    public string Name => Constants.Tools.SearchCodeName;

    public ToolRisk Risk => ToolRisk.ReadOnly;

    public bool CanHandle(string input) =>
        Constants.Tools.SearchPrefixes.Any(prefix =>
            input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken = default)
    {
        var term = ToolInput.Argument(input);
        if (term.Length < Constants.Limits.MinSearchTermLength)
        {
            return string.Format(
                Constants.Messages.SearchTermTooShortTemplate,
                Constants.Limits.MinSearchTermLength);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(
            Math.Max(Constants.Timeouts.MinimumSeconds, settings.SearchTimeoutSeconds)));

        try
        {
            var matches = await Task.Run(() => Search(term, timeout.Token), timeout.Token);
            return matches.Count == 0
                ? Constants.Messages.NoFilesFound
                : string.Join(Environment.NewLine, matches);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Constants.Messages.SearchTimedOut;
        }
    }

    private List<string> Search(string term, CancellationToken cancellationToken)
    {
        var found = new List<string>();
        var ignorePatterns = ReadIgnorePatterns();
        var roots = new List<string> { sandbox.Root };
        roots.AddRange(settings.AllowedFolders.Where(sandbox.IsAllowed));

        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            Walk(root, root, term, ignorePatterns, found, cancellationToken);
            if (found.Count >= settings.MaxResults)
            {
                break;
            }
        }

        return found;
    }

    private void Walk(
        string root,
        string folder,
        string term,
        IReadOnlyList<string> ignorePatterns,
        List<string> found,
        CancellationToken cancellationToken)
    {
        if (found.Count >= settings.MaxResults)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        foreach (var file in Directory.EnumerateFiles(
                     folder,
                     Constants.Paths.AllEntriesPattern,
                     SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!sandbox.IsAllowed(file))
            {
                continue;
            }

            var relative = Path.GetRelativePath(root, file)
                .Replace(Constants.Paths.WindowsSeparator, Constants.Paths.UnixSeparator);
            if (IsIgnored(relative, ignorePatterns) ||
                new FileInfo(file).Length > Constants.Limits.MaxSearchFileBytes)
            {
                continue;
            }

            try
            {
                foreach (var line in File.ReadLines(file))
                {
                    if (line.Contains(term, StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(string.Format(Constants.Messages.SearchResultTemplate, relative, line.Trim()));
                        break;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug(ex, Constants.Messages.LogSearchReadFailure, file);
            }

            if (found.Count >= settings.MaxResults)
            {
                return;
            }
        }

        foreach (var directory in Directory.EnumerateDirectories(
                     folder,
                     Constants.Paths.AllEntriesPattern,
                     SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(directory);
            var relative = Path.GetRelativePath(root, directory)
                .Replace(Constants.Paths.WindowsSeparator, Constants.Paths.UnixSeparator);

            if (!sandbox.IsAllowed(directory) ||
                IgnoredDirectories.Contains(name) ||
                IsIgnored(relative, ignorePatterns))
            {
                continue;
            }

            Walk(root, directory, term, ignorePatterns, found, cancellationToken);
        }
    }

    private IReadOnlyList<string> ReadIgnorePatterns()
    {
        var gitignore = Path.Combine(sandbox.Root, Constants.Paths.GitIgnoreFileName);
        if (!File.Exists(gitignore))
        {
            return [];
        }

        return File.ReadLines(gitignore)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith(Constants.Env.CommentPrefix))
            .Select(line => line.TrimStart(Constants.Paths.UnixSeparator))
            .ToList();
    }

    private static bool IsIgnored(string relativePath, IReadOnlyList<string> patterns) =>
        patterns.Any(pattern =>
            relativePath.Contains(pattern, StringComparison.OrdinalIgnoreCase) ||
            relativePath.EndsWith(pattern, StringComparison.OrdinalIgnoreCase));
}




