// Lê o branch atual com timeout e fallback seguro para fora de um repo Git.
using System.Diagnostics;
using Contracts.Constants;

namespace Harness.Process;

public static class GitBranchReader
{
    public static string Read(string workspace)
    {
        try
        {
            var startInfo = new ProcessStartInfo(
                Constants.ProcessNames.Git,
                Constants.Commands.GitCurrentBranch)
            {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process is null)
            {
                return Constants.Protocol.UnknownBranch;
            }

            var output = process.StandardOutput.ReadToEnd().Trim();
            if (!process.WaitForExit(Constants.Timeouts.GitWaitMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                return Constants.Protocol.UnknownBranch;
            }

            return output.Length == 0 ? Constants.Protocol.UnknownBranch : output;
        }
        catch
        {
            return Constants.Protocol.UnknownBranch;
        }
    }
}




