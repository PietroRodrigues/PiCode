// Interpreta o modo de execução (supervisor, serviço local, ponte stdio ou migração);
// o restante dos argumentos segue para o host genérico.
using Contracts.Constants;

namespace Harness.Configuration;

public enum CliMode
{
    /// <summary>Padrão: sobe a TUI e a supervisiona.</summary>
    Supervise,

    /// <summary>Ponte NDJSON sobre stdin/stdout (compatibilidade/testes).</summary>
    Stdio,

    /// <summary>Serviço local NDJSON em loopback, sem TUI.</summary>
    Serve,

    /// <summary>Executa migrações SQLite e encerra.</summary>
    Migrate
}

public sealed record CliArguments(CliMode Mode, string[] HostArgs);

public static class CliArgumentsParser
{
    // Aceita --serve, --bridge, --bridge stdio, --bridge=stdio e --migrate; o resto vai para o host.
    public static CliArguments Parse(string[] args)
    {
        var mode = CliMode.Supervise;
        var hostArgs = new List<string>();

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];

            if (argument.Equals(Constants.Protocol.ServeFlag, StringComparison.OrdinalIgnoreCase))
            {
                mode = CliMode.Serve;
                continue;
            }

            if (argument.Equals("--migrate", StringComparison.OrdinalIgnoreCase))
            {
                mode = CliMode.Migrate;
                continue;
            }

            if (argument.Equals(Constants.Protocol.BridgeFlag, StringComparison.OrdinalIgnoreCase))
            {
                mode = CliMode.Stdio;

                if (index + 1 < args.Length &&
                    args[index + 1].Equals(
                        Constants.Protocol.BridgeTransportStdio,
                        StringComparison.OrdinalIgnoreCase))
                {
                    index++;
                }

                continue;
            }

            if (argument.StartsWith(Constants.Protocol.BridgeFlagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                mode = CliMode.Stdio;
                continue;
            }

            hostArgs.Add(argument);
        }

        return new CliArguments(mode, hostArgs.ToArray());
    }
}




