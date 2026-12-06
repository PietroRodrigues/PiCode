// Localiza o executável do Ollama e dispara "serve" sem janela e sem herdar o stdout.
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Contracts.Constants;
using Infrastructure.Diagnostics;

namespace Infrastructure.Llm;

public interface IOllamaProcessLauncher
{
    OllamaLaunchResult Start(string? configuredPath);
}

public sealed record OllamaLaunchResult(bool Started, Process? Process, string? Error)
{
    public static OllamaLaunchResult Ok(Process process) => new(true, process, null);

    public static OllamaLaunchResult Fail(string error) => new(false, null, error);
}

public sealed class OllamaProcessLauncher(ILogger<OllamaProcessLauncher> logger) : IOllamaProcessLauncher
{
    public OllamaLaunchResult Start(string? configuredPath)
    {
        var attempts = new List<string>();
        var workingDirectory = Directory.GetCurrentDirectory();
        var logPath = DiagnosticsPaths.File(Constants.Paths.OllamaLogFileName);
        var executableLabel = string.IsNullOrWhiteSpace(configuredPath)
            ? Constants.ProcessNames.Ollama
            : configuredPath.Trim();

        DiagnosticsPaths.Append(
            logPath,
            string.Format(
                Constants.Messages.LogOllamaLaunchAttempt,
                executableLabel,
                workingDirectory));

        foreach (var candidate in Candidates(configuredPath))
        {
            var looksLikePath = candidate.Contains(Path.DirectorySeparatorChar) ||
                                candidate.Contains(Path.AltDirectorySeparatorChar) ||
                                (OperatingSystem.IsWindows() &&
                                 candidate.EndsWith(Constants.ProcessNames.WindowsExecutableSuffix,
                                     StringComparison.OrdinalIgnoreCase));

            if (looksLikePath && !File.Exists(candidate))
            {
                attempts.Add(string.Format(Constants.Messages.MissingFileAttemptTemplate, candidate));
                continue;
            }

            try
            {
                logger.LogInformation(
                    Constants.Messages.LogOllamaLaunchAttempt,
                    candidate,
                    workingDirectory);

                var startInfo = new ProcessStartInfo(candidate)
                {
                    Arguments = Constants.Commands.OllamaServe,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    // Nunca herda o stdout: ele pertence ao NDJSON lido pela TUI.
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    // O supervisor abre um pipe de stdin e o mantém lendo para
                    // detectar EOF (PI_SERVICE_STDIN_SHUTDOWN). Se o Ollama herdar
                    // esse mesmo handle, ele trava antes de abrir a porta 11434.
                    // Um pipe próprio isola o filho do stdin do serviço.
                    RedirectStandardInput = true
                };

                var process = Process.Start(startInfo);
                if (process is null)
                {
                    attempts.Add(string.Format(Constants.Messages.NoProcessCreatedAttemptTemplate, candidate));
                    continue;
                }

                process.OutputDataReceived += (_, args) =>
                    AppendOutput(logPath, Constants.Messages.ArtifactOllamaStdout, args.Data);
                process.ErrorDataReceived += (_, args) =>
                    AppendOutput(logPath, Constants.Messages.ArtifactOllamaStderr, args.Data);
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                logger.LogInformation(
                    Constants.Messages.LogOllamaLaunched,
                    process.Id,
                    candidate,
                    logPath);

                return OllamaLaunchResult.Ok(process);
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException
                                          or UnauthorizedAccessException)
            {
                attempts.Add(string.Format(Constants.Messages.FailedAttemptTemplate, candidate, ex.Message));
            }
        }

        var failure = string.Format(
            Constants.Messages.OllamaLaunchFailureTemplate,
            Constants.Endpoints.OllamaDownload,
            Constants.Env.OllamaExecutable,
            string.Join(Constants.Protocol.AttemptsSeparator, attempts));
        DiagnosticsPaths.Append(logPath, failure);
        return OllamaLaunchResult.Fail(failure);
    }

    private static void AppendOutput(string logPath, string template, string? line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }

        DiagnosticsPaths.Append(logPath, string.Format(template, line));
    }

    private static IEnumerable<string> Candidates(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            yield return configuredPath.Trim();
            yield break;
        }

        yield return Constants.ProcessNames.Ollama;

        if (OperatingSystem.IsWindows())
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Path.Combine(
                local,
                Constants.Paths.ProgramsFolderName,
                Constants.Paths.OllamaFolderName,
                Constants.ProcessNames.OllamaWindowsExecutable);
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Constants.Paths.OllamaFolderName,
                Constants.ProcessNames.OllamaWindowsExecutable);
        }
        else if (OperatingSystem.IsMacOS())
        {
            yield return Constants.Paths.OllamaMacApplicationPath;
            yield return Constants.Paths.OllamaUsrLocalBinPath;
            yield return Constants.Paths.OllamaHomeBrewBinPath;
        }
        else
        {
            yield return Constants.Paths.OllamaUsrLocalBinPath;
            yield return Constants.Paths.OllamaUsrBinPath;
            yield return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Constants.Paths.OllamaHomeFolderName,
                Constants.Paths.BinFolderName,
                Constants.ProcessNames.Ollama);
        }
    }
}




