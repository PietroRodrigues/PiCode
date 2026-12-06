// Session.Info — Fonte de verdade da sessão (modelo de 2 camadas).
using System.Text.Json.Serialization;
using Cst = Contracts.Constants.Constants;

namespace Contracts.Models;

/// <summary>Identificador de modelo (provider + id + variant opcional).</summary>
public sealed record ModelRef(
    [property: JsonPropertyName(Cst.Json.ProviderId)] string ProviderId,
    [property: JsonPropertyName(Cst.Json.Id)] string Id,
    [property: JsonPropertyName(Cst.Json.Variant)] string? Variant = null);

/// <summary>Referência a location (id + diretório).</summary>
public sealed record LocationRef(
    [property: JsonPropertyName(Cst.Json.Id)] string Id,
    [property: JsonPropertyName(Cst.Json.Directory)] string Directory);

/// <summary>Metadado chave-valor simples.</summary>
public sealed record SessionMetadataEntry(
    [property: JsonPropertyName(Cst.Json.Key)] string Key,
    [property: JsonPropertyName(Cst.Json.Value)] string Value);

/// <summary>Regra de permissão: tool/action/resource -> allow/ask/deny.</summary>
public sealed record PermissionRule(
    [property: JsonPropertyName(Cst.Json.Tool)] string Tool,
    [property: JsonPropertyName(Cst.Json.Action)] string Action,
    [property: JsonPropertyName(Cst.Json.Resource)] string Resource,
    [property: JsonPropertyName(Cst.Json.Decision)] PermissionDecision Decision);

/// <summary>Decisão de permissão.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PermissionDecision { Allow, Auto, Ask, Deny }

/// <summary>Conjunto de regras de permissão.</summary>
public sealed record PermissionRuleset(
    [property: JsonPropertyName(Cst.Json.Rules)] PermissionRule[] Rules);

/// <summary>Configuração de revert/undo.</summary>
public sealed record SessionRevert(
    [property: JsonPropertyName(Cst.Json.MessageId)] string MessageId,
    [property: JsonPropertyName(Cst.Json.Files)] bool Files,
    [property: JsonPropertyName(Cst.Json.Stage)] RevertStage Stage);

/// <summary>Estágio do revert.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RevertStage { Staged, Committed, Cleared }

/// <summary>Valor monetário em centavos de USD.</summary>
public sealed record MoneyUsd(
    [property: JsonPropertyName(Cst.Json.Cents)] long Cents);

/// <summary>Uso de tokens (prompt/completion/total).</summary>
public sealed record TokenUsageInfo(
    [property: JsonPropertyName(Cst.Json.Prompt)] long Prompt,
    [property: JsonPropertyName(Cst.Json.Completion)] long Completion,
    [property: JsonPropertyName(Cst.Json.Total)] long Total);

/// <summary>Timestamp de sessão.</summary>
public sealed record SessionTime(
    [property: JsonPropertyName(Cst.Json.Created)] DateTimeOffset Created,
    [property: JsonPropertyName(Cst.Json.Updated)] DateTimeOffset Updated,
    [property: JsonPropertyName(Cst.Json.Busy)] DateTimeOffset? Busy = null,
    [property: JsonPropertyName(Cst.Json.Idle)] DateTimeOffset? Idle = null,
    [property: JsonPropertyName(Cst.Json.Viewed)] DateTimeOffset? Viewed = null,
    [property: JsonPropertyName(Cst.Json.Archived)] DateTimeOffset? Archived = null);

/// <summary>Boundary de fork (before/through + messageId).</summary>
public sealed record ForkBoundary(
    [property: JsonPropertyName(Cst.Json.Type)] string Type,
    [property: JsonPropertyName(Cst.Json.MessageId)] string MessageId);

/// <summary>Informação de fork (sessionId + boundary).</summary>
public sealed record SessionFork(
    [property: JsonPropertyName(Cst.Json.SessionId)] string SessionId,
    [property: JsonPropertyName(Cst.Json.Boundary)] ForkBoundary Boundary);

/// <summary>Resultado final da sessão.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SessionOutcome { Succeeded, Failed, Interrupted }

/// <summary>Session.Info — registro principal da sessão (camada 1).</summary>
public sealed record SessionInfo(
    [property: JsonPropertyName(Cst.Json.Id)] string Id,
    [property: JsonPropertyName(Cst.Json.ParentId)] string? ParentId = null,
    [property: JsonPropertyName(Cst.Json.Fork)] SessionFork? Fork = null,
    [property: JsonPropertyName(Cst.Json.ProjectId)] string ProjectId = "",
    [property: JsonPropertyName(Cst.Json.AgentId)] string? AgentId = null,
    [property: JsonPropertyName(Cst.Json.Model)] ModelRef? Model = null,
    [property: JsonPropertyName(Cst.Json.Cost)] MoneyUsd? Cost = null,
    [property: JsonPropertyName(Cst.Json.Tokens)] TokenUsageInfo? Tokens = null,
    [property: JsonPropertyName(Cst.Json.Outcome)] SessionOutcome? Outcome = null,
    [property: JsonPropertyName(Cst.Json.Time)] SessionTime? Time = null,
    [property: JsonPropertyName(Cst.Json.Title)] string? Title = null,
    [property: JsonPropertyName(Cst.Json.Location)] LocationRef? Location = null,
    [property: JsonPropertyName(Cst.Json.Subpath)] string? Subpath = null,
    [property: JsonPropertyName(Cst.Json.Metadata)] SessionMetadataEntry[]? Metadata = null,
    [property: JsonPropertyName(Cst.Json.Permissions)] PermissionRuleset? Permissions = null,
    [property: JsonPropertyName(Cst.Json.Revert)] SessionRevert? Revert = null);





