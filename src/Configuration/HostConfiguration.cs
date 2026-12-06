// Configuração já resolvida do host: evita reler env/variáveis espalhadas pelo Program.
using Microsoft.Extensions.Logging;
using Contracts.Models;
using Core.Engine;
using Core.Policies;
using Harness.Logging;
using Infrastructure.Options;

namespace Harness.Configuration;

public sealed record HostConfiguration(
    OllamaSettings Ollama,
    AgentRuntimeSettings Agent,
    ToolSettings Tools,
    SessionSettings Sessions,
    ServiceSettings Service,
    string Workspace,
    WorkspaceSandboxPolicy Sandbox,
    AgentSettings AgentCore,
    SessionSnapshot InitialSession,
    LogLevel? MinimumLevel,
    string LogPath)
{
    public void ConfigureLogging(ILoggingBuilder logging)
    {
        if (MinimumLevel is { } level)
        {
            logging.SetMinimumLevel(level);
        }

        logging.ClearProviders();
        logging.AddProvider(new HostFileLoggerProvider(LogPath));
    }
}




