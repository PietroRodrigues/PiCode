// Comandos da TUI para o Harness. O correlationId do envelope identifica o turno.
using Contracts.Models;

namespace Contracts.Protocol;

public static class CommandTypes
{
    public const string PromptSubmit = "prompt_submit";
    public const string InterruptTurn = "interrupt_turn";
    public const string ToolDecision = "tool_decision";
    public const string SessionSwitch = "session_switch";
    public const string SessionClear = "session_clear";
    public const string SessionList = "session_list";
    public const string SessionDelete = "session_delete";
    // NOVOS (Fases 1-4)
    public const string SessionFork = "session_fork";
    public const string SessionRename = "session_rename";
    public const string SessionCompact = "session_compact";
    public const string SessionRevertStage = "session_revert_stage";
    public const string SessionRevertCommit = "session_revert_commit";
    public const string SessionRevertClear = "session_revert_clear";
    public const string ShellExecute = "shell_execute";
    public const string SkillActivate = "skill_activate";
    public const string AgentSwitch = "agent_switch";
    public const string ModelSwitch = "model_switch";
    public const string InboxCancel = "inbox_cancel";
    public const string InboxSteer = "inbox_steer";
    public const string InboxQueue = "inbox_queue";
    public const string Doctor = "doctor";
    public const string SessionExport = "session_export";
    public const string SessionImport = "session_import";
    public const string ConfigGet = "config_get";
    public const string ConfigSet = "config_set";
}

public sealed record PromptSubmit(string Text, string? SessionId = null);

public sealed record InterruptTurn(string? Reason = null, string? SessionId = null);

public sealed record ToolDecision(string ToolRequestId, bool Approved, string? Reason = null);

public sealed record SessionSwitch(string SessionId);

public sealed record SessionClear(bool ClearHistory = true, string? SessionId = null);

public sealed record SessionListRequest();

public sealed record SessionDeleteRequest(string SessionId);

// NOVOS: Command records para os novos tipos
public sealed record SessionForkRequest(string SessionId, string? BeforeMessageId = null);
public sealed record SessionRenameRequest(string SessionId, string Title);
public sealed record SessionCompactRequest(string SessionId, CompactionReason Reason = CompactionReason.Manual);
public sealed record SessionRevertStageRequest(string SessionId, string MessageId, bool Files = true);
public sealed record SessionRevertCommitRequest(string SessionId);
public sealed record SessionRevertClearRequest(string SessionId);
public sealed record ShellExecuteRequest(string SessionId, string Command, string? Cwd = null);
public sealed record SkillActivateRequest(string SessionId, string SkillId);
public sealed record AgentSwitchRequest(string SessionId, string AgentId);
public sealed record ModelSwitchRequest(string SessionId, ModelRef Model);
public sealed record InboxCancelRequest(string SessionId, string InboxId);
public sealed record InboxSteerRequest(string SessionId, string InboxId, string Direction);
public sealed record InboxQueueRequest(string SessionId, string Type, string PayloadJson);
public sealed record DoctorRequest(string? SessionId = null);
public sealed record SessionExportRequest(string SessionId, string? Path = null);
public sealed record SessionImportRequest(string Path, string? NewSessionId = null);
public sealed record ConfigGetRequest(string Key, string? SessionId = null);
public sealed record ConfigSetRequest(string Key, string Value, string? SessionId = null);




