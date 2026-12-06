// Faz o binding das seções, aplica variáveis de ambiente e resolve workspace/log.
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Contracts.Constants;
using Contracts.Models;
using Core.Engine;
using Core.Policies;
using Harness.Process;
using Infrastructure.Diagnostics;
using Infrastructure.Options;

namespace Harness.Configuration;

public static class HostConfigurationLoader
{
    public static HostConfiguration Load(IConfiguration configuration)
    {
        var ollama = configuration.GetSection(Constants.Configuration.OllamaSection).Get<OllamaSettings>()
                     ?? new OllamaSettings();
        var agent = configuration.GetSection(Constants.Configuration.AgentSection).Get<AgentRuntimeSettings>()
                    ?? new AgentRuntimeSettings();
        var tools = configuration.GetSection(Constants.Configuration.ToolsSection).Get<ToolSettings>()
                    ?? new ToolSettings();
        var sessions = configuration.GetSection(Constants.Configuration.SessionsSection).Get<SessionSettings>()
                       ?? new SessionSettings();
        var service = configuration.GetSection(Constants.Configuration.ServiceSection).Get<ServiceSettings>()
                      ?? new ServiceSettings();

        ApplyEnvironment(ollama, agent, tools, sessions, service);

        var workspace = Path.GetFullPath(
            Environment.GetEnvironmentVariable(Constants.Env.PiWorkspace) ?? Directory.GetCurrentDirectory());
        service.ResolveEndpointPath(workspace);
        var sandbox = new WorkspaceSandboxPolicy(workspace, tools.AllowedFolders, tools.AllowShell);

        var initialSession = SessionSnapshot.Create(
            Guid.NewGuid().ToString(Constants.Formats.GuidN),
            ollama.Model,
            agent.AgentName,
            workspace,
            GitBranchReader.Read(workspace),
            agent.ContextWindowTokens);

        return new HostConfiguration(
            ollama,
            agent,
            tools,
            sessions,
            service,
            workspace,
            sandbox,
            new AgentSettings(
                agent.SystemPrompt,
                agent.ContextWindowTokens,
                agent.MaxHistoryMessages),
            initialSession,
            ParseLevel(Environment.GetEnvironmentVariable(Constants.Env.PiLogLevel)),
            ResolveLogPath());
    }

    private static void ApplyEnvironment(
        OllamaSettings ollama,
        AgentRuntimeSettings agent,
        ToolSettings tools,
        SessionSettings sessions,
        ServiceSettings service)
    {
        ollama.BaseUrl = Environment.GetEnvironmentVariable(Constants.Env.OllamaBaseUrl) ?? ollama.BaseUrl;
        ollama.Model = Environment.GetEnvironmentVariable(Constants.Env.PiModel) ?? ollama.Model;
        ollama.ExecutablePath =
            Environment.GetEnvironmentVariable(Constants.Env.OllamaExecutable) ?? ollama.ExecutablePath;
        ollama.AutoStart = ParseBool(
            Environment.GetEnvironmentVariable(Constants.Env.OllamaAutoStart),
            ollama.AutoStart);
        ollama.StopOnExit = ParseBool(
            Environment.GetEnvironmentVariable(Constants.Env.OllamaStopOnExit),
            ollama.StopOnExit);

        if (int.TryParse(
                Environment.GetEnvironmentVariable(Constants.Env.PiContextWindowTokens),
                out var context))
        {
            agent.ContextWindowTokens = context;
        }

        sessions.Directory =
            Environment.GetEnvironmentVariable(Constants.Env.PiSessionDir) ?? sessions.Directory;

        service.EndpointFile =
            Environment.GetEnvironmentVariable(Constants.Env.PiHostEndpoint) ?? service.EndpointFile;

        if (int.TryParse(
                Environment.GetEnvironmentVariable(Constants.Env.PiHostPort),
                out var hostPort) &&
            hostPort is >= 0 and <= 65535)
        {
            service.Port = hostPort;
        }

        tools.AllowShell = ParseBool(
            Environment.GetEnvironmentVariable(Constants.Env.PiAllowShell),
            tools.AllowShell);
    }

    private static bool ParseBool(string? value, bool fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        if (value is Constants.Protocol.TrueValue ||
            value.Equals(Constants.Protocol.TrueWord, StringComparison.OrdinalIgnoreCase)) return true;
        if (value is Constants.Protocol.FalseValue ||
            value.Equals(Constants.Protocol.FalseWord, StringComparison.OrdinalIgnoreCase)) return false;
        return fallback;
    }

    private static LogLevel? ParseLevel(string? value) =>
        Enum.TryParse<LogLevel>(value, ignoreCase: true, out var level) ? level : null;

    private static string ResolveLogPath()
    {
        var configured = Environment.GetEnvironmentVariable(Constants.Env.PiHostLog) ??
                         Path.Combine(
                             DiagnosticsPaths.DebugDirectory(),
                             Constants.Paths.HostLogFileName);

        var full = Path.GetFullPath(configured);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        return full;
    }
}




