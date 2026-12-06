// Eventos do Harness para a TUI. stream_delta com Final encerra o turno;
// tool_request espera um tool_decision antes de executar a ferramenta.
using Contracts.Models;

namespace Contracts.Protocol;

public static class EventTypes
{
    public const string SessionSnapshot = "session_snapshot";
    public const string StreamDelta = "stream_delta";
    public const string ToolRequest = "tool_request";
    public const string ToolResult = "tool_result";
    public const string ContextMetrics = "context_metrics";
    public const string ErrorEvent = "error_event";
    public const string SessionListResult = "session_list_result";
    public const string SessionDeleteResult = "session_delete_result";
    // NOVOS (Fases 1-4)
    public const string SessionForked = "session_forked";
    public const string SessionRenamed = "session_renamed";
    public const string CompactionStarted = "compaction_started";
    public const string CompactionCompleted = "compaction_completed";
    public const string CompactionFailed = "compaction_failed";
    public const string RevertStaged = "revert_staged";
    public const string RevertCommitted = "revert_committed";
    public const string RevertCleared = "revert_cleared";
    public const string ShellStarted = "shell_started";
    public const string ShellOutput = "shell_output";
    public const string ShellEnded = "shell_ended";
    public const string SkillActivated = "skill_activated";
    public const string AgentSwitched = "agent_switched";
    public const string ModelSwitched = "model_switched";
    public const string InboxAdmitted = "inbox_admitted";
    public const string InboxDelivered = "inbox_delivered";
    public const string InboxCancelled = "inbox_cancelled";
    public const string Thought = "thought";
    public const string DoctorResult = "doctor_result";
    public const string SessionExported = "session_exported";
    public const string SessionImported = "session_imported";
    public const string ConfigResult = "config_result";
}

public static class ErrorCodes
{
    public const string InvalidMessage = "invalid_message";
    public const string UnsupportedVersion = "unsupported_version";
    public const string EmptyPrompt = "empty_prompt";
    public const string UnknownCommand = "unknown_command";
    public const string ToolDenied = "tool_denied";
    public const string ToolTimeout = "tool_timeout";
    public const string LlmFailure = "llm_failure";
    public const string SessionFailure = "session_failure";
    public const string Internal = "internal";
}

public sealed record SessionSnapshotEvent(SessionSnapshot Session);

public sealed record StreamDelta(string Text, bool Final = false);

public sealed record ToolRequest(
    string ToolRequestId,
    string Name,
    string Input,
    string Risk,
    bool RequiresDecision);

public sealed record ToolResult(string ToolRequestId, string Name, bool Ok, string Text);

public sealed record ContextMetrics(int Used, int Limit, double Percent);

public sealed record ErrorInfo(string Code, string Message);

public sealed record SessionListResult(IReadOnlyList<SessionMetadata> Sessions);

public sealed record SessionDeleteResult(string SessionId);

// NOVOS: Event records para os novos tipos
public sealed record SessionForkedEvent(string SessionId, string ForkedFromSessionId, string BoundaryType, string BoundaryMessageId);
public sealed record SessionRenamedEvent(string SessionId, string Title);
public sealed record CompactionStartedEvent(string SessionId, string CompactionId, CompactionReason Reason);
public sealed record CompactionCompletedEvent(string SessionId, string CompactionId, string Summary, ModelRef? Model, MoneyUsd? Cost, TokenUsageInfo? Tokens);
public sealed record CompactionFailedEvent(string SessionId, string CompactionId, string Error);
public sealed record RevertStagedEvent(string SessionId, string MessageId, bool Files);
public sealed record RevertCommittedEvent(string SessionId);
public sealed record RevertClearedEvent(string SessionId);
public sealed record ShellStartedEvent(string SessionId, string ShellId, string Command);
public sealed record ShellOutputEvent(string SessionId, string ShellId, string Stdout, string Stderr);
public sealed record ShellEndedEvent(string SessionId, string ShellId, int ExitCode);
public sealed record SkillActivatedEvent(string SessionId, string SkillId, string SkillName);
public sealed record AgentSwitchedEvent(string SessionId, string AgentId, string? PreviousAgentId);
public sealed record ModelSwitchedEvent(string SessionId, ModelRef Model, ModelRef? PreviousModel);
public sealed record InboxAdmittedEvent(string SessionId, string InboxId, string Type);
public sealed record InboxDeliveredEvent(string SessionId, string InboxId);
public sealed record InboxCancelledEvent(string SessionId, string InboxId);
public sealed record ThoughtEvent(string SessionId, string Text);
public sealed record DoctorResultEvent(string SessionId, string Report);
public sealed record SessionExportedEvent(string SessionId, string Path);
public sealed record SessionImportedEvent(string SessionId, string ImportedFrom);
public sealed record ConfigResultEvent(string SessionId, string Key, string? Value);




