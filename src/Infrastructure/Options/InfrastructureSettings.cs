// Configurações tipadas dos adaptadores. O Host faz o binding e injeta estas instâncias.
using Contracts.Constants;

namespace Infrastructure.Options;

public sealed class OllamaSettings
{
    public string BaseUrl { get; set; } = Constants.Defaults.BaseUrl;
    public string Model { get; set; } = Constants.Defaults.Model;
    public int TimeoutSeconds { get; set; } = Constants.Defaults.TimeoutSeconds;
    public bool AutoStart { get; set; } = Constants.Defaults.AutoStart;
    public int StartupTimeoutSeconds { get; set; } = Constants.Defaults.StartupTimeoutSeconds;
    public string? ExecutablePath { get; set; }
    public bool StopOnExit { get; set; } = Constants.Defaults.StopOnExit;
}

public sealed class AgentRuntimeSettings
{
    public string SystemPrompt { get; set; } = Constants.Defaults.SystemPrompt;

    public int ContextWindowTokens { get; set; } = Constants.Defaults.ContextWindowTokens;
    public int MaxHistoryMessages { get; set; } = Constants.Defaults.MaxHistoryMessages;
    public string AgentName { get; set; } = Constants.Defaults.AgentName;
}

public sealed class ToolSettings
{
    public string[] AllowedFolders { get; set; } = [];
    public int MaxResults { get; set; } = Constants.Defaults.MaxResults;
    public int SearchTimeoutSeconds { get; set; } = Constants.Defaults.SearchTimeoutSeconds;
    public int MaxReadBytes { get; set; } = Constants.Defaults.MaxReadBytes;
    public int MaxOutputCharacters { get; set; } = Constants.Defaults.MaxOutputCharacters;
    public int ShellTimeoutSeconds { get; set; } = Constants.Defaults.ShellTimeoutSeconds;
    public bool AllowShell { get; set; } = Constants.Defaults.AllowShell;
}

public sealed class SessionSettings
{
    public string Directory { get; set; } = Constants.Defaults.SessionDirectory;
}




