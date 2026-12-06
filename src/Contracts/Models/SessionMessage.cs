// Session.Message.Info — Base polimórfica para mensagens do transcript (camada 2).
using System.Text.Json.Serialization;
using Cst = Contracts.Constants.Constants;

namespace Contracts.Models;

/// <summary>Timestamp de mensagem.</summary>
public sealed record MessageTime(
    [property: JsonPropertyName(Cst.Json.Created)] DateTimeOffset Created);

/// <summary>Arquivos anexados ao prompt.</summary>
public sealed record PromptFiles(
    [property: JsonPropertyName(Cst.Json.Files)] string[] Files);

/// <summary>Erro de sessão.</summary>
public sealed record SessionError(
    [property: JsonPropertyName(Cst.Json.Code)] string Code,
    [property: JsonPropertyName(Cst.Json.Message)] string Message);

/// <summary>Base polimórfica para todas as mensagens de sessão.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = Cst.Json.Type)]
[JsonDerivedType(typeof(UserMessage), Cst.Roles.User)]
[JsonDerivedType(typeof(AssistantMessage), Cst.Roles.Assistant)]
[JsonDerivedType(typeof(AgentSelectedMessage), "agent-switched")]
[JsonDerivedType(typeof(ModelSelectedMessage), "model-switched")]
[JsonDerivedType(typeof(LocationSwitchedMessage), "location-switched")]
[JsonDerivedType(typeof(SyntheticMessage), "synthetic")]
[JsonDerivedType(typeof(SystemMessage), Cst.Roles.System)]
[JsonDerivedType(typeof(SkillMessage), "skill")]
[JsonDerivedType(typeof(ShellMessage), "shell")]
[JsonDerivedType(typeof(CompactionMessage), "compaction")]
[JsonDerivedType(typeof(IdleMessage), "idle")]
public abstract record SessionMessageBase(
    [property: JsonPropertyName(Cst.Json.Id)] string Id,
    [property: JsonPropertyName(Cst.Json.Metadata)] Dictionary<string, object>? Metadata,
    [property: JsonPropertyName(Cst.Json.Time)] MessageTime Time);

// ===== USER / ASSISTANT / SYSTEM / SYNTHETIC =====

/// <summary>Mensagem do usuário.</summary>
public sealed record UserMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Text)] string Text,
    [property: JsonPropertyName(Cst.Json.Files)] PromptFiles? Files = null,
    [property: JsonPropertyName(Cst.Json.Agents)] string[]? Agents = null,
    [property: JsonPropertyName(Cst.Json.Skills)] string[]? Skills = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Mensagem do assistente com conteúdo estruturado.</summary>
public sealed record AssistantMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Agent)] string AgentId,
    [property: JsonPropertyName(Cst.Json.Model)] ModelRef Model,
    [property: JsonPropertyName(Cst.Json.Content)] AssistantContent[] Content,
    [property: JsonPropertyName(Cst.Json.Snapshot)] AssistantSnapshot? Snapshot = null,
    [property: JsonPropertyName(Cst.Json.Finish)] FinishReason? Finish = null,
    [property: JsonPropertyName(Cst.Json.RawFinish)] string? RawFinish = null,
    [property: JsonPropertyName(Cst.Json.Native)] Dictionary<string, object>? Native = null,
    [property: JsonPropertyName(Cst.Json.Cost)] MoneyUsd? Cost = null,
    [property: JsonPropertyName(Cst.Json.Tokens)] TokenUsageInfo? Tokens = null,
    [property: JsonPropertyName(Cst.Json.Error)] SessionError? Error = null,
    [property: JsonPropertyName(Cst.Json.Retry)] AssistantRetry? Retry = null,
    [property: JsonPropertyName(Cst.Json.Time)] AssistantTime? AssistantTime = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? BaseTime = null)
    : SessionMessageBase(Id, Metadata, BaseTime ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Conteúdo da resposta do assistente (texto, reasoning, tool).</summary>
public sealed record AssistantContent(
    [property: JsonPropertyName(Cst.Json.Type)] AssistantContentType Type,
    [property: JsonPropertyName(Cst.Json.Text)] string? Text = null,
    [property: JsonPropertyName(Cst.Json.Reasoning)] string? Reasoning = null,
    [property: JsonPropertyName(Cst.Json.Tool)] AssistantToolCall? Tool = null);

/// <summary>Tipo de conteúdo do assistente.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AssistantContentType { Text, Reasoning, Tool }

/// <summary>Chamada de ferramenta pelo assistente.</summary>
public sealed record AssistantToolCall(
    [property: JsonPropertyName(Cst.Json.Id)] string Id,
    [property: JsonPropertyName(Cst.Json.Name)] string Name,
    [property: JsonPropertyName(Cst.Json.Executed)] bool? Executed = null,
    [property: JsonPropertyName(Cst.Json.Native)] Dictionary<string, object>? Native = null,
    [property: JsonPropertyName(Cst.Json.State)] ToolState? State = null,
    [property: JsonPropertyName(Cst.Json.Time)] ToolTime? Time = null);

/// <summary>Estado da ferramenta durante execução.</summary>
public sealed record ToolState(
    [property: JsonPropertyName(Cst.Json.Status)] ToolStatus Status,
    [property: JsonPropertyName(Cst.Json.Input)] string? Input = null,
    [property: JsonPropertyName(Cst.Json.InputStructured)] Dictionary<string, object>? InputStructured = null,
    [property: JsonPropertyName(Cst.Json.Content)] ToolContent[]? Content = null,
    [property: JsonPropertyName(Cst.Json.Metadata)] Dictionary<string, object>? Metadata = null,
    [property: JsonPropertyName(Cst.Json.Error)] SessionError? Error = null);

/// <summary>Conteúdo de resultado de ferramenta.</summary>
public sealed record ToolContent(
    [property: JsonPropertyName(Cst.Json.Type)] string Type,
    [property: JsonPropertyName(Cst.Json.Text)] string? Text = null);

/// <summary>Status da ferramenta.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ToolStatus { Streaming, Running, Completed, Error }

/// <summary>Timestamps da ferramenta.</summary>
public sealed record ToolTime(
    [property: JsonPropertyName(Cst.Json.Created)] DateTimeOffset Created,
    [property: JsonPropertyName(Cst.Json.Ran)] DateTimeOffset? Ran = null,
    [property: JsonPropertyName(Cst.Json.Completed)] DateTimeOffset? Completed = null);

/// <summary>Snapshot de arquivos no início/fim da resposta do assistente.</summary>
public sealed record AssistantSnapshot(
    [property: JsonPropertyName(Cst.Json.StartSnapshotId)] string? StartSnapshotId = null,
    [property: JsonPropertyName(Cst.Json.EndSnapshotId)] string? EndSnapshotId = null,
    [property: JsonPropertyName(Cst.Json.Files)] string[]? Files = null);

/// <summary>Informação de retry do assistente.</summary>
public sealed record AssistantRetry(
    [property: JsonPropertyName(Cst.Json.Attempt)] int Attempt,
    [property: JsonPropertyName(Cst.Json.At)] DateTimeOffset At,
    [property: JsonPropertyName(Cst.Json.Error)] SessionError Error);

/// <summary>Timestamps da resposta do assistente.</summary>
public sealed record AssistantTime(
    [property: JsonPropertyName(Cst.Json.Created)] DateTimeOffset Created,
    [property: JsonPropertyName(Cst.Json.FirstToken)] DateTimeOffset? FirstToken = null,
    [property: JsonPropertyName(Cst.Json.Streamed)] DateTimeOffset? Streamed = null,
    [property: JsonPropertyName(Cst.Json.Completed)] DateTimeOffset? Completed = null);

/// <summary>Motivo de finalização da resposta.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FinishReason { Stop, Length, ToolCalls, Error, Cancelled }

// ===== CONTROL MESSAGES =====

/// <summary>Evento de troca de agente ativo.</summary>
public sealed record AgentSelectedMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Agent)] string AgentId,
    [property: JsonPropertyName(Cst.Json.PreviousAgent)] string? PreviousAgentId = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Evento de troca de modelo ativo.</summary>
public sealed record ModelSelectedMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Model)] ModelRef Model,
    [property: JsonPropertyName(Cst.Json.PreviousModel)] ModelRef? PreviousModel = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Evento de troca de location/projeto.</summary>
public sealed record LocationSwitchedMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Location)] LocationRef Location,
    [property: JsonPropertyName(Cst.Json.ProjectId)] string? ProjectId = null,
    [property: JsonPropertyName(Cst.Json.Subpath)] string? Subpath = null,
    [property: JsonPropertyName(Cst.Json.Previous)] LocationSwitchedPrevious? Previous = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Location anterior no evento de troca.</summary>
public sealed record LocationSwitchedPrevious(
    [property: JsonPropertyName(Cst.Json.Location)] LocationRef Location,
    [property: JsonPropertyName(Cst.Json.ProjectId)] string? ProjectId = null,
    [property: JsonPropertyName(Cst.Json.Subpath)] string? Subpath = null);

/// <summary>Mensagem sintética (gerada pelo sistema, não pelo usuário nem modelo).</summary>
public sealed record SyntheticMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Text)] string Text,
    [property: JsonPropertyName(Cst.Json.Description)] string? Description = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Mensagem de sistema (ex: compactação, erro, info).</summary>
public sealed record SystemMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Text)] string Text,
    [property: JsonPropertyName(Cst.Json.Description)] string? Description = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Mensagem de ativação de skill.</summary>
public sealed record SkillMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.SkillId)] string SkillId,
    [property: JsonPropertyName(Cst.Json.SkillName)] string SkillName,
    [property: JsonPropertyName(Cst.Json.Text)] string Text,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

// ===== SHELL =====

/// <summary>Mensagem de execução de shell.</summary>
public sealed record ShellMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.ShellId)] string ShellId,
    [property: JsonPropertyName(Cst.Json.Command)] string Command,
    [property: JsonPropertyName(Cst.Json.Status)] ShellStatus Status,
    [property: JsonPropertyName(Cst.Json.ExitCode)] int? ExitCode = null,
    [property: JsonPropertyName(Cst.Json.Output)] ShellOutput? Output = null,
    [property: JsonPropertyName(Cst.Json.Time)] ShellTime? ShellTime = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? BaseTime = null)
    : SessionMessageBase(Id, Metadata, BaseTime ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Status da execução de shell.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShellStatus { Started, Running, Completed, Failed }

/// <summary>Saída do shell (stdout/stderr).</summary>
public sealed record ShellOutput(
    [property: JsonPropertyName(Cst.Json.Stdout)] string Stdout,
    [property: JsonPropertyName(Cst.Json.Stderr)] string Stderr);

/// <summary>Timestamps do shell.</summary>
public sealed record ShellTime(
    [property: JsonPropertyName(Cst.Json.Created)] DateTimeOffset Created,
    [property: JsonPropertyName(Cst.Json.Completed)] DateTimeOffset? Completed = null);

// ===== COMPACTION =====

/// <summary>Mensagem de compactação do histórico.</summary>
public sealed record CompactionMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Status)] CompactionStatus Status,
    [property: JsonPropertyName(Cst.Json.Reason)] CompactionReason Reason,
    [property: JsonPropertyName(Cst.Json.Summary)] string Summary,
    [property: JsonPropertyName(Cst.Json.Model)] ModelRef? Model = null,
    [property: JsonPropertyName(Cst.Json.Native)] Dictionary<string, object>? Native = null,
    [property: JsonPropertyName(Cst.Json.Cost)] MoneyUsd? Cost = null,
    [property: JsonPropertyName(Cst.Json.Tokens)] TokenUsageInfo? Tokens = null,
    [property: JsonPropertyName(Cst.Json.Error)] SessionError? Error = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Status da compactação.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CompactionStatus { Running, Completed, Failed }

/// <summary>Motivo da compactação (auto/manual).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CompactionReason { Auto, Manual }

// ===== IDLE MARKER =====

/// <summary>Marcador de sessão ociosa (fim de turno).</summary>
public sealed record IdleMessage(
    string Id,
    [property: JsonPropertyName(Cst.Json.Outcome)] SessionOutcome Outcome,
    [property: JsonPropertyName(Cst.Json.Error)] SessionError? Error = null,
    Dictionary<string, object>? Metadata = null,
    MessageTime? Time = null)
    : SessionMessageBase(Id, Metadata, Time ?? new MessageTime(DateTimeOffset.UtcNow));

/// <summary>Type alias para uso conveniente — union discriminada via JsonPolymorphic.</summary>
public abstract record SessionMessage(
    string Id,
    Dictionary<string, object>? Metadata,
    MessageTime Time) : SessionMessageBase(Id, Metadata, Time);





