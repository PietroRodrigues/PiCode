# PiCode — Plano de Arquitetura e Implementação (Revisão Consolidada)

> **Versão:** 2.0  
> **Data:** 2026-12-05  
> **Base:** Auditoria real do `docs/BACKLOG.md` (rev. 2026-12-03) + correções de union types C# + nomes oficiais de agentes  
> **Objetivo:** Reorganizar para arquitetura estilo OpenCode, modelo de dados em **2 camadas** (Session.Info + Session.Message.Info polimórfico), **SQLite com Event Sourcing/Inbox**, paridade com 10 funcionalidades OpenCode, sistema **sempre funcional** em **.NET 11 + TypeScript/Bun + Solid + OpenTUI**.

---

## 1. Visão Arquitetural Alvo

### 1.1 Estrutura de Pastas (Monorepo estilo OpenCode)

```
PiCode/
├── src/
│   ├── Contracts/           # ✅ EXISTENTE — Contratos NDJSON v1 (source of truth)
│   │   ├── Constants/          # PiConstants (centralizado)
│   │   ├── Models/             # SessionInfo, SessionMessage (polimórfico), ContextUsage, etc.
│   │   ├── Protocol/           # Commands, Events, Envelope
│   │   └── Serialization/      # JsonTypeInfoResolver polimórfico
│   │
│   ├── Core/                # ✅ EXISTENTE — Engine do agente (reorganizar namespaces)
│   │   ├── Abstractions/       # ILlmProvider, ISessionRepository, IEventSink, IAgentTool, IPermissionPolicy
│   │   ├── Engine/             # AgentOrchestrator, SessionOrchestratorRegistry, ToolExecutionCoordinator, ContextBudgetManager
│   │   ├── Policies/           # WorkspaceSandboxPolicy, PermissionPolicy
│   │   ├── Session/            # NOVO — SessionService, SessionExecution, SessionInbox, SessionStore, SessionRevert, SessionFork, SessionCompaction
│   │   ├── Agent/              # NOVO — AgentService, AgentProfiles (Builder/Plane/Researcher)
│   │   ├── Tool/               # NOVO — ToolRegistry, ToolExecutor, BuiltInTools
│   │   ├── Skill/              # NOVO — SkillService, SkillLoader
│   │   ├── Location/           # NOVO — LocationService, ProjectService, WorkspaceService
│   │   ├── Event/              # NOVO — EventStore, EventBus, SessionEvent
│   │   └── Persistence/        # NOVO — SqliteSessionRepository, SqliteEventStore, MigrationRunner
│   │
│   ├── Infrastructure/      # ✅ EXISTENTE — Implementações concretas
│   │   ├── Llm/                # OllamaProvider, OllamaBootstrapper, ModelCapabilities
│   │   ├── Persistence/        # JsonSessionRepository → MIGRAR para SqliteSessionRepository
│   │   ├── Tools/              # ReadFile, EditFile, ListDirectory, SearchCode, ExecuteShell, GitTools, GlobTool
│   │   ├── Diagnostics/        # DiagnosticsPaths, Logging
│   │   └── MCP/                # NOVO — McpClient, McpToolAdapter
│   │
│   ├── Host/                # NOVO — Composition root (era Program.cs + PiRuntime)
│   │   ├── Configuration/      # HostConfiguration, CliArguments, ServiceSettings
│   │   ├── Server/             # LocalHostServer, HostEndpoint, ClientConnection
│   │   ├── Bridge/             # CommandDispatcher, CommandRouter, NdjsonReader/Writer
│   │   ├── Process/            # PiRuntime, TuiProcessSupervisor, ShutdownSequence
│   │   └── DependencyInjection/ # Service registration
│   │
│   └── Tui/                 # ✅ EXISTENTE — TypeScript/Bun/Solid/OpenTUI
│       ├── src/
│       │   ├── protocol/       # schema.ts, transports/, topology.ts
│       │   ├── state/          # reducers.ts, sessionStore.ts, sessionTabs.ts
│       │   ├── ui/             # App.tsx, ChatView, CommandMenu, ApprovalModal, etc.
│       │   ├── telemetry/      # fileLogger.ts
│       │   └── index.ts
│       ├── package.json
│       └── tsconfig.json
│
├── tests/
│   ├── Core.Tests/
│   ├── Infrastructure.Tests/
│   ├── Host.Tests/
│   └── Tui.Tests/           # Playwright + unit tests
│
├── docs/
│   ├── BACKLOG.md              # ✅ EXISTENTE
│   ├── ARCHITECTURE_PLAN.md    # ESTE ARQUIVO
│   └── protocol-v1.md          # Documentação do protocolo NDJSON
│
├── Directory.Packages.props    # Centralized NuGet versions
├── PiCode.sln
└── global.json                 # .NET SDK version (11.x)
```

### 1.2 Mapeamento OpenCode → PiCode

| OpenCode Package | PiCode Projeto/Namespace | Status |
|------------------|--------------------------|--------|
| `@opencode/schema` | `Contracts` | ✅ Existe (expandir) |
| `@opencode/protocol` | `Contracts.Protocol` | ✅ Existe |
| `@opencode/core` | `Core` | ✅ Existe (reorganizar) |
| `@opencode/server` | `Host` (server bits) | ✅ Parcial |
| `@opencode/client` | `Tui` (protocol client) | ✅ Existe |
| `@opencode/cli` | `Host` (CLI entry) | ✅ Parcial |
| `@opencode/tui` | `Tui` | ✅ Existe |
| `@opencode/ai` | `Core.Abstractions.ILlmProvider` + `Infrastructure.Llm` | ✅ Existe |
| `@opencode/plugin` | `Core.Skill` + `Infrastructure.MCP` | 🆕 Novo |
| `@opencode/data` | `Core.Persistence` + `Core.Event` | 🆕 Novo |
| `@opencode/simulation` | Testes de integração | 🆕 Novo |

---

## 2. Modelo de Dados — 2 Camadas (Session.Info + Session.Message.Info Polimórfico)

### 2.1 Session.Info (C# Record — Fonte de Verdade)

```csharp
// Contracts/Models/SessionInfo.cs
namespace Contracts.Models;

public sealed record SessionInfo(
    string Id,
    string? ParentId,
    SessionFork? Fork,
    string ProjectId,
    string? AgentId,
    ModelRef? Model,
    MoneyUsd Cost,
    TokenUsageInfo Tokens,
    SessionOutcome? Outcome,
    SessionTime Time,
    string? Title,
    LocationRef Location,
    string? Subpath,
    SessionMetadata? Metadata,
    PermissionRuleset? Permissions,
    SessionRevert? Revert
);

public sealed record SessionTime(
    DateTimeOffset Created,
    DateTimeOffset Updated,
    DateTimeOffset? Busy,
    DateTimeOffset? Idle,
    DateTimeOffset? Viewed,
    DateTimeOffset? Archived
);

public sealed record SessionFork(string SessionId, ForkBoundary Boundary);
public sealed record ForkBoundary(string Type, string MessageId); // "before" | "through"

public enum SessionOutcome { Succeeded, Failed, Interrupted }

public sealed record ModelRef(string ProviderId, string Id, string? Variant);
public sealed record LocationRef(string Id, string Directory);
public sealed record SessionMetadata(string Key, string Value);
public sealed record PermissionRuleset(PermissionRule[] Rules);
public sealed record PermissionRule(string Tool, string Action, string Resource, PermissionDecision Decision);
public enum PermissionDecision { Allow, Ask, Deny }
public sealed record SessionRevert(string MessageId, bool Files, RevertStage Stage);
public enum RevertStage { Staged, Committed, Cleared }
public sealed record MoneyUsd(long Cents);
public sealed record TokenUsageInfo(long Prompt, long Completion, long Total);
```

### 2.2 Session.Message.Info — Base Polimórfica com System.Text.Json (C# 12/.NET 8+)

```csharp
// Contracts/Models/SessionMessage.cs
namespace Contracts.Models;

using System.Text.Json.Serialization;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(UserMessage), "user")]
[JsonDerivedType(typeof(AssistantMessage), "assistant")]
[JsonDerivedType(typeof(AgentSelectedMessage), "agent-switched")]
[JsonDerivedType(typeof(ModelSelectedMessage), "model-switched")]
[JsonDerivedType(typeof(LocationSwitchedMessage), "location-switched")]
[JsonDerivedType(typeof(SyntheticMessage), "synthetic")]
[JsonDerivedType(typeof(SystemMessage), "system")]
[JsonDerivedType(typeof(SkillMessage), "skill")]
[JsonDerivedType(typeof(ShellMessage), "shell")]
[JsonDerivedType(typeof(CompactionMessage), "compaction")]
[JsonDerivedType(typeof(IdleMessage), "idle")]
public abstract record SessionMessageBase(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("metadata")] Dictionary<string, object>? Metadata,
    [property: JsonPropertyName("time")] MessageTime Time
);

public sealed record MessageTime(
    [property: JsonPropertyName("created")] DateTimeOffset Created
);

// ===== USER / ASSISTANT / SYSTEM / SYNTHETIC =====
public sealed record UserMessage(
    string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("files")] PromptFiles Files,
    [property: JsonPropertyName("agents")] string[] Agents,
    [property: JsonPropertyName("skills")] string[] Skills,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record AssistantMessage(
    string Id,
    [property: JsonPropertyName("agent")] string AgentId,
    [property: JsonPropertyName("model")] ModelRef Model,
    [property: JsonPropertyName("content")] AssistantContent[] Content,
    [property: JsonPropertyName("snapshot")] AssistantSnapshot? Snapshot,
    [property: JsonPropertyName("finish")] FinishReason? Finish,
    [property: JsonPropertyName("rawFinish")] string? RawFinish,
    [property: JsonPropertyName("native")] Dictionary<string, object>? Native,
    [property: JsonPropertyName("cost")] MoneyUsd? Cost,
    [property: JsonPropertyName("tokens")] TokenUsageInfo? Tokens,
    [property: JsonPropertyName("error")] SessionError? Error,
    [property: JsonPropertyName("retry")] AssistantRetry? Retry,
    [property: JsonPropertyName("time")] AssistantTime Time,
    Dictionary<string, object>? Metadata,
    MessageTime BaseTime
) : SessionMessageBase(Id, Metadata, BaseTime);

public sealed record AssistantContent(
    [property: JsonPropertyName("type")] AssistantContentType Type,
    [property: JsonPropertyName("text")] string? Text,
    [property: JsonPropertyName("reasoning")] string? Reasoning,
    [property: JsonPropertyName("tool")] AssistantToolCall? Tool
);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AssistantContentType { Text, Reasoning, Tool }

public sealed record AssistantToolCall(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("executed")] bool? Executed,
    [property: JsonPropertyName("native")] Dictionary<string, object>? Native,
    [property: JsonPropertyName("state")] ToolState State,
    [property: JsonPropertyName("time")] ToolTime Time
);

public sealed record ToolState(
    [property: JsonPropertyName("status")] ToolStatus Status,
    [property: JsonPropertyName("input")] string? Input,
    [property: JsonPropertyName("inputStructured")] Dictionary<string, object>? InputStructured,
    [property: JsonPropertyName("content")] Content[]? Content,
    [property: JsonPropertyName("metadata")] Dictionary<string, object>? Metadata,
    [property: JsonPropertyName("error")] SessionError? Error
);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ToolStatus { Streaming, Running, Completed, Error }

public sealed record ToolTime(
    [property: JsonPropertyName("created")] DateTimeOffset Created,
    [property: JsonPropertyName("ran")] DateTimeOffset? Ran,
    [property: JsonPropertyName("completed")] DateTimeOffset? Completed
);

public sealed record AssistantSnapshot(
    [property: JsonPropertyName("startSnapshotId")] string? StartSnapshotId,
    [property: JsonPropertyName("endSnapshotId")] string? EndSnapshotId,
    [property: JsonPropertyName("files")] string[]? Files
);

public sealed record AssistantRetry(
    [property: JsonPropertyName("attempt")] int Attempt,
    [property: JsonPropertyName("at")] DateTimeOffset At,
    [property: JsonPropertyName("error")] SessionError Error
);

public sealed record AssistantTime(
    [property: JsonPropertyName("created")] DateTimeOffset Created,
    [property: JsonPropertyName("firstToken")] DateTimeOffset? FirstToken,
    [property: JsonPropertyName("streamed")] DateTimeOffset? Streamed,
    [property: JsonPropertyName("completed")] DateTimeOffset? Completed
);

// ===== CONTROL MESSAGES =====
public sealed record AgentSelectedMessage(
    string Id,
    [property: JsonPropertyName("agent")] string AgentId,
    [property: JsonPropertyName("previousAgent")] string? PreviousAgentId,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record ModelSelectedMessage(
    string Id,
    [property: JsonPropertyName("model")] ModelRef Model,
    [property: JsonPropertyName("previousModel")] ModelRef? PreviousModel,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record LocationSwitchedMessage(
    string Id,
    [property: JsonPropertyName("location")] LocationRef Location,
    [property: JsonPropertyName("projectId")] string? ProjectId,
    [property: JsonPropertyName("subpath")] string? Subpath,
    [property: JsonPropertyName("previous")] LocationSwitchedPrevious? Previous,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record LocationSwitchedPrevious(
    [property: JsonPropertyName("location")] LocationRef Location,
    [property: JsonPropertyName("projectId")] string? ProjectId,
    [property: JsonPropertyName("subpath")] string? Subpath
);

public sealed record SyntheticMessage(
    string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("description")] string? Description,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record SystemMessage(
    string Id,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("description")] string? Description,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record SkillMessage(
    string Id,
    [property: JsonPropertyName("skillId")] string SkillId,
    [property: JsonPropertyName("skillName")] string SkillName,
    [property: JsonPropertyName("text")] string Text,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

public sealed record ShellMessage(
    string Id,
    [property: JsonPropertyName("shellId")] string ShellId,
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("status")] ShellStatus Status,
    [property: JsonPropertyName("exitCode")] int? ExitCode,
    [property: JsonPropertyName("output")] ShellOutput? Output,
    [property: JsonPropertyName("time")] ShellTime Time,
    Dictionary<string, object>? Metadata,
    MessageTime BaseTime
) : SessionMessageBase(Id, Metadata, BaseTime);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ShellStatus { Started, Running, Completed, Failed }

public sealed record ShellOutput(
    [property: JsonPropertyName("stdout")] string Stdout,
    [property: JsonPropertyName("stderr")] string Stderr
);

public sealed record ShellTime(
    [property: JsonPropertyName("created")] DateTimeOffset Created,
    [property: JsonPropertyName("completed")] DateTimeOffset? Completed
);

// ===== COMPACTION =====
public sealed record CompactionMessage(
    string Id,
    [property: JsonPropertyName("status")] CompactionStatus Status,
    [property: JsonPropertyName("reason")] CompactionReason Reason,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("model")] ModelRef? Model,
    [property: JsonPropertyName("native")] Dictionary<string, object>? Native,
    [property: JsonPropertyName("cost")] MoneyUsd? Cost,
    [property: JsonPropertyName("tokens")] TokenUsageInfo? Tokens,
    [property: JsonPropertyName("error")] SessionError? Error,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CompactionStatus { Running, Completed, Failed }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CompactionReason { Auto, Manual }

// ===== IDLE MARKER =====
public sealed record IdleMessage(
    string Id,
    [property: JsonPropertyName("outcome")] SessionOutcome Outcome,
    [property: JsonPropertyName("error")] SessionError? Error,
    Dictionary<string, object>? Metadata,
    MessageTime Time
) : SessionMessageBase(Id, Metadata, Time);

// Type alias para uso conveniente
public abstract record SessionMessage : SessionMessageBase; // Discriminated union via JsonPolymorphic
```

### 2.3 JsonTypeInfoResolver (Source Generator para AOT/Trim)

```csharp
// Contracts/Serialization/SessionJsonContext.cs
namespace Contracts.Serialization;

using System.Text.Json.Serialization;
using Contracts.Models;

[JsonSerializable(typeof(SessionInfo))]
[JsonSerializable(typeof(SessionMessageBase))]
[JsonSerializable(typeof(UserMessage))]
[JsonSerializable(typeof(AssistantMessage))]
[JsonSerializable(typeof(AgentSelectedMessage))]
[JsonSerializable(typeof(ModelSelectedMessage))]
[JsonSerializable(typeof(LocationSwitchedMessage))]
[JsonSerializable(typeof(SyntheticMessage))]
[JsonSerializable(typeof(SystemMessage))]
[JsonSerializable(typeof(SkillMessage))]
[JsonSerializable(typeof(ShellMessage))]
[JsonSerializable(typeof(CompactionMessage))]
[JsonSerializable(typeof(IdleMessage))]
[JsonSerializable(typeof(SessionFork))]
[JsonSerializable(typeof(ForkBoundary))]
[JsonSerializable(typeof(ModelRef))]
[JsonSerializable(typeof(LocationRef))]
[JsonSerializable(typeof(SessionMetadata))]
[JsonSerializable(typeof(PermissionRuleset))]
[JsonSerializable(typeof(PermissionRule))]
[JsonSerializable(typeof(SessionRevert))]
[JsonSerializable(typeof(MoneyUsd))]
[JsonSerializable(typeof(TokenUsageInfo))]
[JsonSerializable(typeof(AssistantContent))]
[JsonSerializable(typeof(AssistantToolCall))]
[JsonSerializable(typeof(ToolState))]
[JsonSerializable(typeof(AssistantSnapshot))]
[JsonSerializable(typeof(AssistantRetry))]
[JsonSerializable(typeof(AssistantTime))]
[JsonSerializable(typeof(LocationSwitchedPrevious))]
[JsonSerializable(typeof(ShellOutput))]
[JsonSerializable(typeof(ShellTime))]
[JsonSerializable(typeof(SessionTime))]
[JsonSerializable(typeof(PromptFiles))]
[JsonSerializable(typeof(SessionError))]
[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Metadata,
    UseStringEnumConverter = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase
)]
public partial class SessionJsonContext : JsonSerializerContext
{
    // O source generator cria a resolução de tipos polimórficos automaticamente
}
```

**Uso no código:**
```csharp
var options = new JsonSerializerOptions(SessionJsonContext.Default.Options);
var json = JsonSerializer.Serialize(message, options);
var msg = JsonSerializer.Deserialize<SessionMessageBase>(json, options);
```

---

## 3. Persistência — SQLite com Event Sourcing + Inbox

### 3.1 Schema SQLite

```sql
-- Sessions table (projection of SessionInfo)
CREATE TABLE sessions (
    id TEXT PRIMARY KEY,
    parent_id TEXT,
    fork_session_id TEXT,
    fork_boundary_type TEXT,
    fork_boundary_message_id TEXT,
    project_id TEXT NOT NULL,
    agent_id TEXT,
    model_provider_id TEXT,
    model_id TEXT,
    model_variant TEXT,
    cost_usd_cents INTEGER DEFAULT 0,
    tokens_prompt INTEGER DEFAULT 0,
    tokens_completion INTEGER DEFAULT 0,
    tokens_total INTEGER DEFAULT 0,
    outcome TEXT, -- 'succeeded' | 'failed' | 'interrupted'
    created_at INTEGER NOT NULL, updated_at INTEGER NOT NULL,
    busy_at INTEGER, idle_at INTEGER, viewed_at INTEGER, archived_at INTEGER,
    title TEXT, location_id TEXT NOT NULL, location_directory TEXT NOT NULL,
    subpath TEXT, metadata_json TEXT, permissions_json TEXT, revert_json TEXT
);

-- Event store (append-only durable log)
CREATE TABLE session_events (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    session_id TEXT NOT NULL, seq INTEGER NOT NULL,
    type TEXT NOT NULL, payload_json TEXT NOT NULL, created_at INTEGER NOT NULL,
    UNIQUE(session_id, seq)
);
CREATE INDEX idx_session_events_session_seq ON session_events(session_id, seq);

-- Inbox (durable admitted work not yet visible)
CREATE TABLE session_inbox (
    id TEXT PRIMARY KEY, session_id TEXT NOT NULL,
    type TEXT NOT NULL, payload_json TEXT NOT NULL,
    delivery TEXT NOT NULL, status TEXT NOT NULL,
    admitted_at INTEGER, delivered_at INTEGER, created_at INTEGER NOT NULL
);
CREATE INDEX idx_session_inbox_session_status ON session_inbox(session_id, status);

-- Messages projection (for search/display)
CREATE TABLE session_messages (
    id TEXT PRIMARY KEY, session_id TEXT NOT NULL, seq INTEGER NOT NULL,
    type TEXT NOT NULL, payload_json TEXT NOT NULL, created_at INTEGER NOT NULL,
    UNIQUE(session_id, seq)
);
CREATE INDEX idx_session_messages_session_seq ON session_messages(session_id, seq);

-- FTS5 for session content search
CREATE VIRTUAL TABLE session_messages_fts USING fts5(
    session_id UNINDEXED, message_id UNINDEXED, type UNINDEXED, content,
    tokenize='porter unicode61'
);

-- Skills, Agents, Migrations tables...
```

---

## 4. Funcionalidades OpenCode a Implementar (10 itens)

| # | Funcionalidade | OpenCode Ref | PiCode Implementação |
|---|----------------|--------------|----------------------|
| 1 | **Inbox/Admission Pattern** | `SessionInbox`, `Session.prompt()` | `SessionInboxService`, `SessionService.AdmitPromptAsync()` |
| 2 | **Event Sourcing Completo** | `Bus`, `SessionEvent`, `SessionStore` | `EventStore`, `SessionEvent` types, `EventBus` |
| 3 | **Session Fork** | `Session.fork()`, `SessionFork` | `SessionService.ForkAsync()`, `SessionFork` model |
| 4 | **Compaction Semântica** | `Session.compact()`, `CompactionMessage` | `SessionService.CompactAsync()`, `CompactionMessage`, LLM summary |
| 5 | **Revert/Undo** | `Session.revert.stage/commit/clear` | `RevertService`, file snapshots em `.pi-harness/snapshots/` |
| 6 | **Agents/Subagents** | `Agent` service, `Plan`/`Build` | `AgentService`, perfis: **Builder/Plane/Researcher** |
| 7 | **Location/Project/Workspace** | `Location`, `Project`, `Workspace` | `LocationService`, `ProjectService`, `WorkspaceService` |
| 8 | **Permissions Ruleset** | `Permission.Ruleset`, `PermissionPolicy` | `PermissionPolicy`, `PermissionRuleset`, per-tool/action/path |
| 9 | **Shell Integration** | `Session.shell()`, `ShellMessage` | `SessionService.RunShellAsync()`, `ShellMessage`, PTY opcional |
| 10 | **Skills System** | `Skill`, `Session.skill()` | `SkillService`, `SKILL.md` loader, `ActivateSkillAsync()` |

---

## 5. Fases de Implementação Incremental

### Fase 0 — Preparação e Fundação (Semanas 1-2) ✅ **Manter funcional**

| Item | Descrição | Backlog Ref | Entregável |
|------|-----------|-------------|------------|
| 0.1 | Criar pastas `Core/Session`, `Core/Event`, `Core/Agent`, `Core/Skill`, `Core/Location`, `Core/Persistence` | — | Namespaces organizados |
| 0.2 | Adicionar `Microsoft.Data.Sqlite`, `Dapper` ao `Directory.Packages.props` | — | Dependências centralizadas |
| 0.3 | Criar `SqliteSessionRepository` vazio delegando para `JsonSessionRepository` atual | 19 | Adapter funcional, testes passam |
| 0.4 | Implementar novo modelo `SessionInfo` + `SessionMessageBase` polimórfico em `Contracts/Models` com `[JsonPolymorphic]` | 40, 55 | Contratos v2 alinhados, source generator |
| 0.5 | Atualizar `ProtocolEnvelope` e `EventTypes`/`CommandTypes` para novos tipos (inbox, fork, compaction, revert, skill, shell) | 55, 57-59 | Protocolo NDJSON v1 estendido |
| 0.6 | Atualizar `Tui/src/protocol/schema.ts` espelhando novos contratos (gerar via script) | 55 | TUI compila, tipos alinhados |
| 0.7 | Configurar migração SQLite (tabela `schema_migrations`) e script `dotnet run --migrate` | 87 | Migração v1 aplicável |
| 0.8 | Remover `SessionReady` do `Contracts.Protocol.Events` | 54 | Contrato limpo |

**Critério de saída:** Build verde, testes existentes passam, TUI conecta e mostra sessões.

---

### Fase 1 — Inbox + Event Sourcing + SessionExecution (Semanas 3-4)

| Item | Descrição | Backlog Ref | Entregável |
|------|-----------|-------------|------------|
| 1.1 | `SessionInboxService` com `AdmitPromptAsync`, `AdmitCompactionAsync`, `Cancel/Steer/QueueInbox` | 70, 72 | Inbox durável em SQLite |
| 1.2 | `EventStore` (append-only) e `EventBus` (pub/sub em memória + persistência) | 66, 70 | Event log completo |
| 1.3 | `SessionExecution` com claim de execução, `Wake`, `Interrupt`, `Resume`, `AwaitIdle` | 3, 64, 70 | Execução por sessão isolada |
| 1.4 | Refatorar `AgentOrchestrator` para consumir da `Inbox` em vez de `RunTurnAsync` direto | 3, 7 | Loop baseado em inbox |
| 1.5 | Atualizar `CommandRouter` para usar `SessionService.PromptAsync` (admission) — honrar `prompt_submit.sessionId` | 43, 57 | `sessionId` funcionando |
| 1.6 | `SessionService` façade unificando `Get/Fork/Switch/Delete/Compact/Revert/Shell/Skill` | 46, 47, 76 | API única de sessão |
| 1.7 | Honrar `session_clear.clearHistory` e `tool_decision.reason` no dispatcher | 58, 59 | Payloads respeitados |
| 1.8 | `think` mode no `OllamaProvider` + evento `thought` no protocolo | 8, 56 | Reasoning streaming |
| 1.9 | Regex search em `SearchCodeTool` + nova tool `glob_files` | 15, 68 | Busca avançada |
| 1.10 | Retry com backoff no `OllamaProvider` (Polly) | 30 | Resiliência |
| 1.11 | `ApprovalModal` sem truncamento (remover `LIMITS.approvalInputChars`) | 39 | UX completa |
| 1.12 | Separar `closeTab` de `deleteSession` na TUI | 63 | Proteção contra perda |
| 1.13 | Testes de integração: prompt → inbox → execution → persistência → snapshot | 66 | Cobertura completa |

**Critério de saída:** Turno completo via inbox; eventos persistem; múltiplas sessões concorrentes; interrupt/resume funcional; payloads NDJSON respeitados.

---

### Fase 2 — Fork + Compaction + Revert (Semanas 5-6)

| Item | Descrição | Backlog Ref | Entregável |
|------|-----------|-------------|------------|
| 2.1 | `SessionService.ForkAsync(sessionId, beforeMessageId?)` — copia histórico até boundary | 76 | Fork funcional |
| 2.2 | `CompactionService` — determinística (item 4 ✅) + opção de resumo via LLM (semantic) | 4, 72 | Duas estratégias |
| 2.3 | `SessionService.CompactAsync()` — admite compaction na inbox, gera `CompactionMessage` | 72 | Compaction no loop |
| 2.4 | `RevertService` — `Stage(messageId, files?)`, `Commit()`, `Clear()` — snapshots de arquivos | 83 | Undo/redo de arquivos |
| 2.5 | `SessionMessage` union types: `CompactionMessage`, `IdleMessage` já na base polimórfica | 72 | Tipos no transcript |
| 2.6 | TUI: indicador visual de compaction, botão de revert no chat | 35, 39 | UX completa |
| 2.7 | Renomear sessão manualmente (persistir título) | 61 | Metadados editáveis |
| 2.8 | Persistir abas entre reinícios (TUI localStorage) | 62 | UX contínua |

**Critério de saída:** Fork cria sessão filha; compaction (auto/manual) funciona; revert restaura arquivos; transcript imutável preservado.

---

### Fase 3 — Agents + Permissions + Location/Project (Semanas 7-8)

| Item | Descrição | Backlog Ref | Entregável |
|------|-----------|-------------|------------|
| 3.1 | `AgentService` — CRUD de agentes, perfis **Builder/Plane/Researcher** (nomes oficiais PiCode) | 70, 71 | 3 perfis configuráveis |
| 3.2 | `AgentProfile` — `instructions`, `allowedTools[]`, `permissions`, `mode` (primary/subagent) | 70 | Perfis ricos |
| 3.3 | `PermissionPolicy` baseado em `PermissionRuleset` (tool/action/path, allow/ask/deny) | 29, 67 | Política granular |
| 3.4 | `LocationService` + `ProjectService` — resolve `LocationRef` → `ProjectId`, `WorkspaceService` para worktrees | 84 | Hierarquia Location/Project |
| 3.5 | Persistir `agentId` em `SessionInfo` e `SessionMetadata` | 71 | Agente por sessão |
| 3.6 | Multi-provider routing (Ollama + OpenAI-compatible local) | 17, 60 | Providers reais |
| 3.7 | Comando `/model` ao vivo + inventário de modelos | 18, 60 | Troca dinâmica |
| 3.8 | Credenciais seguras (DPAPI/Credential Manager) + protocolo API key | 36, 48 | Segurança |
| 3.9 | TUI: seletor de agente na barra de abas, indicador de perfil ativo | 35, 71 | UX de agentes |
| 3.10 | ModelCapabilities real (consulta `/api/show`) | 65 | Capacidades precisas |
| 3.11 | Turnos simultâneos em abas diferentes (SessionExecution por sessão) | 64 | Concorrência real |

**Critério de saída:** 3 agentes funcionais; permissões por ferramenta/caminho; location/project resolvido; worktree básico; multi-provider; turnos simultâneos.

---

### Fase 4 — Shell + Skills + MCP (Semanas 9-10)

| Item | Descrição | Backlog Ref | Entregável |
|------|-----------|-------------|------------|
| 4.1 | `SessionService.RunShellAsync(command)` — executa via `ProcessJob`, stream output, gera `ShellMessage` | 13, 34, 89 | Shell com streaming |
| 4.2 | Tool streaming output (progresso de ferramentas) | 34 | Output incremental |
| 4.3 | `SkillService` — descobre `SKILL.md` em `.pi-harness/skills/` e projeto, carrega sob demanda | 81 | Skills funcionais |
| 4.4 | `SessionService.ActivateSkillAsync(skillId)` — injeta conteúdo na inbox como synthetic | 81 | Skill no loop |
| 4.5 | `McpClient` (C# SDK oficial) — stdio transport, descoberta de tools, adapter para `IAgentTool` | 23 | MCP local cliente |
| 4.6 | Ferramentas Git: `git_status`, `git_diff`, `git_log` (read-only) | 74 | Contexto Git |
| 4.7 | PTY opcional (Porta.Pty) — atrás de flag, não substitui `execute_shell` | 89 | Terminal interativo |

**Critério de saída:** Shell interativo (opcional PTY); skills carregam; MCP tools aparecem no catálogo; Git tools funcionam.

---

### Fase 5 — Polimento, Busca, Diagnóstico, CI (Semanas 11-12)

| Item | Descrição | Backlog Ref | Entregável |
|------|-----------|-------------|------------|
| 5.1 | FTS5 indexação de `session_messages` + `SessionService.SearchAsync(query)` | 73, 87 | Busca full-text |
| 5.2 | `/doctor` — diagnóstico SDK, Bun, Ollama, modelo, workspace, permissões, sessões, protocolo | 77 | Comando funcional |
| 5.3 | Export/Import sessão (JSON portável, validação, IDs conflitantes) | 75 | Portabilidade |
| 5.4 | CI multiplataforma (Windows/Linux/macOS) | 42 | GitHub Actions matrix |
| 5.5 | Limpeza código legado, `SessionReady` removido, payloads ignorados corrigidos | 41, 54, 57-59 | Código limpo |
| 5.6 | Documentação `protocol-v1.md`, `ARCHITECTURE.md`, README atualizados | 40, 55 | Docs sincronizadas |
| 5.7 | Testes E2E (Playwright) para fluxos principais | 66 | Suite verde |
| 5.8 | Histórico local de prompts (TUI) | 78 | UX |
| 5.9 | Configuração validada no startup (precedência appsettings/.env/env) | 79 | Fail-fast |
| 5.10 | Comandos Markdown personalizados (`/review`, `/explain`, `/test`) | 80 | Extensibilidade |
| 5.11 | Avaliar Tree-sitter (PoC) — não bloqueante | 86 | Decisão técnica |

**Critério de saída:** Sistema pronto para uso diário; paridade OpenCode core atingida; CI verde em 3 OS.

---

## 6. Auditoria Real do BACKLOG.md → Fases

### 6.1 Itens ✅ CONCLUÍDOS (Não entram nas fases — já implementados)

| Item | Descrição | Status |
|------|-----------|--------|
| 1 | Transporte NDJSON e bridge | ✅ |
| 2 | Harness, DI e supervisão da TUI | ✅ |
| 3 | Turno do agente, streaming e cancelamento | ✅ |
| 4 | Compactação atômica do histórico (determinística) | ✅ |
| 5 | Snapshot imutável da sessão | ✅ |
| 6 | Orçamento de contexto calibrado | ✅ |
| 7 | Tool calling e fallback textual | ✅ |
| 9 | Leitura paginada de arquivos | ✅ |
| 10 | Listagem de diretórios | ✅ |
| 11 | Criação e edição de arquivos | ✅ |
| 12 | Ferramenta de escrita separada (fechado — `create_file` dentro de `edit_file`) | ✅ |
| 13 | Execução de shell (básico) | ✅ |
| 14 | Busca de código textual (literal) | ✅ |
| 16 | Provider Ollama | ✅ |
| 19 | Persistência de sessões (JSONL) | ✅ |
| 20 | Histórico e troca de sessão na TUI | ✅ |
| 22 | Roteamento por capacidade (P3-1) — *não é P0, permanece ⬜ no backlog* | ⬜ |
| 28 | Limite do NdjsonReader em bytes | ✅ |
| 29 | Sandbox, blocklist e permissões (básico) | ✅ |
| 32 | Telemetria local da TUI | ✅ |
| 38 | Aparência com efeito real (TUI-4) — *pendente no backlog* | ⬜ |
| 40 | Contratos centralizados e CI | ✅ |
| 43 | prompt_submit | ✅ |
| 44 | interrupt_turn | ✅ |
| 45 | tool_decision | ✅ |
| 46 | session_switch + lista real | ✅ |
| 47 | session_clear (Ctrl+L) | ✅ |
| 49 | session_snapshot | ✅ |
| 50 | stream_delta | ✅ |
| 51 | tool_request / tool_result | ✅ |
| 52 | context_metrics (dados reais Ollama) | ✅ |
| 53 | error_event | ✅ |
| 55 | Espelhar esquemas TS | ✅ |

### 6.2 Itens ⚠️ ANOMALIAS / PARCIALMENTE FEITOS (Corrigidos nas Fases)

| Item | Problema | Fase |
|------|----------|------|
| 8 | `think` fixo em `false` no OllamaProvider | 1.8 |
| 15 | Regex search pendente | 1.9 |
| 17 | Multi-provider routing | 3.6 |
| 18 | Comando `/model` ao vivo | 3.7 |
| 21 | Modo agentic headless | 5 (CLI entry) |
| 23 | MCP client | 4.5 |
| 24 | Tree-sitter | 5.11 (PoC) |
| 25 | Plan-and-execute | 3.1 (Plane agent) |
| 27 | Multimodal | 5 (futuro) |
| 30 | Retry Ollama | 1.10 |
| 33 | Métricas reais | 1 (já emite `eval_count`) |
| 34 | Tool streaming | 4.2 |
| 35 | Menu `/` ações reais | 3.9 |
| 36 | Credenciais seguras | 3.8 |
| 37 | Estado real `execute_shell` | 3.1 (UI) |
| 39 | ApprovalModal truncado | 1.11 |
| 41 | Limpeza legado | 5.5 |
| 42 | CI multiplataforma | 5.4 |
| 48 | API key protocolo | 3.8 |
| 54 | Remover `SessionReady` | 0.8 |
| 56 | `think` fixo | 1.8 |
| 57 | `prompt_submit.sessionId` ignorado | 1.5 |
| 58 | `session_clear.clearHistory` ignorado | 1.7 |
| 59 | `tool_decision.reason` ignorado | 1.7 |
| 60 | Providers/modelos reais | 3.6, 3.7 |
| 61 | Renomear sessão | 2.7 |
| 62 | Persistir abas | 2.8 |
| 63 | Separar close/delete | 1.12 |
| 64 | Turnos simultâneos | 3.11 |
| 65 | Capacidades modelo | 3.10 |
| 66 | Testes tool calling | 1.13 |
| 67 | Permissões granulares | 3.3 |
| 68 | Glob files | 1.9 |
| 69 | Resultados padronizados | 1 (ToolExecutionResult) |
| 70 | Perfis Plan/Build/Review | 3.1 (Builder/Plane/Researcher) |
| 71 | Persistir agente por sessão | 3.5 |
| 72 | Compaction semântica | 2.2 |
| 73 | Pesquisa sessões | 5.1 |
| 74 | Git tools | 4.6 |
| 75 | Export/Import | 5.3 |
| 76 | Fork | 2.1 |
| 77 | /doctor | 5.2 |
| 78 | Histórico prompts | 5.8 |
| 79 | Config validada | 5.9 |
| 80 | Comandos Markdown | 5.10 |
| 81 | SKILL.md | 4.3 |
| 82 | Subagentes | 3.1 (Researcher subagent) |
| 83 | Snapshots arquivos | 2.4 |
| 84 | Worktrees | 3.4 |
| 85 | Web search | 5 (opcional) |
| 86 | Tree-sitter | 5.11 |
| 87 | SQLite FTS | 5.1 |
| 88 | Microsoft.Extensions.AI | 5 (PoC) |
| 89 | PTY | 4.7 |

---

## 7. Agentes PiCode — Nomes Oficiais e Perfis

| Perfil OpenCode | **Perfil PiCode (Oficial)** | Descrição | Ferramentas Permitidas | Permissões Padrão |
|-----------------|----------------------------|-----------|------------------------|-------------------|
| `build` | **Builder** | Executa tarefas de desenvolvimento completas | Todas (`*`) | `read: allow`, `write: ask`, `shell: ask` |
| `plan` | **Plane** | Explora, analisa, planeja — **sem escrita** | `read_file`, `list_directory`, `search_code`, `glob_files`, `git_status`, `git_diff` | `read: allow`, `write: deny`, `shell: deny` |
| `general` (subagent) | **Researcher** (subagent) | Delegação para pesquisa profunda isolada | Configurável (herda do pai) | Herda do pai, nunca amplia |

**Configuração (`.pi-harness/agents.json`):**
```json
{
  "agents": [
    { "id": "builder", "name": "Builder", "mode": "primary", "instructions": "...", "tools": ["*"], "permissions": { "read_file": "allow", "edit_file": "ask", "execute_shell": "ask" }},
    { "id": "plane", "name": "Plane", "mode": "primary", "instructions": "...", "tools": ["read_file", "list_directory", "search_code", "glob_files", "git_status", "git_diff"], "permissions": { "read_file": "allow", "edit_file": "deny", "execute_shell": "deny" }},
    { "id": "researcher", "name": "Researcher", "mode": "subagent", "instructions": "...", "tools": ["read_file", "list_directory", "search_code", "glob_files"], "permissions": {} }
  ],
  "default": "builder"
}
```

**Comandos/Eventos relacionados:**
- `agent_switch` — troca agente ativo (`Builder` | `Plane`)
- `skill_activate` — ativa skill (disponível para todos)
- Subagent `Researcher` invocado via delegação interna (não exposto no seletor TUI)

---

## 8. Protocolo NDJSON v1 — Novos Comandos/Eventos

### 8.1 Novos Comandos (TUI → Host)

```typescript
// Tui/src/protocol/schema.ts
export const COMMAND_TYPES = {
  // ... existentes
  promptSubmit: "prompt_submit",
  interruptTurn: "interrupt_turn",
  toolDecision: "tool_decision",
  sessionSwitch: "session_switch",
  sessionClear: "session_clear",
  sessionList: "session_list",
  sessionDelete: "session_delete",
  // NOVOS (Fases 1-4)
  sessionFork: "session_fork",
  sessionRename: "session_rename",
  sessionCompact: "session_compact",
  sessionRevertStage: "session_revert_stage",
  sessionRevertCommit: "session_revert_commit",
  sessionRevertClear: "session_revert_clear",
  shellExecute: "shell_execute",
  skillActivate: "skill_activate",
  agentSwitch: "agent_switch",
  modelSwitch: "model_switch",
  inboxCancel: "inbox_cancel",
  inboxSteer: "inbox_steer",
  inboxQueue: "inbox_queue",
  doctor: "doctor",
  sessionExport: "session_export",
  sessionImport: "session_import",
  configGet: "config_get",
  configSet: "config_set",
} as const;
```

### 8.2 Novos Eventos (Host → TUI)

```typescript
export const EVENT_TYPES = {
  // ... existentes
  sessionSnapshot: "session_snapshot",
  streamDelta: "stream_delta",
  toolRequest: "tool_request",
  toolResult: "tool_result",
  contextMetrics: "context_metrics",
  errorEvent: "error_event",
  sessionListResult: "session_list_result",
  sessionDeleteResult: "session_delete_result",
  // NOVOS
  sessionForked: "session_forked",
  sessionRenamed: "session_renamed",
  compactionStarted: "compaction_started",
  compactionCompleted: "compaction_completed",
  compactionFailed: "compaction_failed",
  revertStaged: "revert_staged",
  revertCommitted: "revert_committed",
  revertCleared: "revert_cleared",
  shellStarted: "shell_started",
  shellOutput: "shell_output",
  shellEnded: "shell_ended",
  skillActivated: "skill_activated",
  agentSwitched: "agent_switched",
  modelSwitched: "model_switched",
  inboxAdmitted: "inbox_admitted",
  inboxDelivered: "inbox_delivered",
  inboxCancelled: "inbox_cancelled",
  thought: "thought",
  doctorResult: "doctor_result",
  sessionExported: "session_exported",
  sessionImported: "session_imported",
  configResult: "config_result",
} as const;
```

---

## 9. Critérios de "Done" por Fase

| Fase | Build | Testes .NET | Testes TUI | Lint/Typecheck | Funcionalidade Chave |
|------|-------|-------------|------------|----------------|----------------------|
| 0 | ✅ | ✅ (existentes) | ✅ | ✅ | TUI conecta, sessões listam, contratos v2 compilam |
| 1 | ✅ | ✅ (novos + existentes) | ✅ | ✅ | Turno via inbox, interrupt/resume, múltiplas sessões, payloads NDJSON respeitados, think mode, approval sem truncamento |
| 2 | ✅ | ✅ | ✅ | ✅ | Fork, Compaction (determinística + semântica), Revert, rename sessão, persistir abas |
| 3 | ✅ | ✅ | ✅ | ✅ | 3 agentes (Builder/Plane/Researcher), permissões granulares, location/project, multi-provider, turnos simultâneos |
| 4 | ✅ | ✅ | ✅ | ✅ | Shell streaming, Skills, MCP, Git tools, PTY opcional |
| 5 | ✅ | ✅ | ✅ (Playwright E2E) | ✅ | Busca FTS, /doctor, export/import, CI 3 OS, comandos Markdown |

**Em toda fase:** `dotnet build`, `dotnet test`, `cd src/Tui && bun run typecheck && bun run test && bun run build` devem passar.

---

## 10. Riscos e Mitigações

| Risco | Probabilidade | Impacto | Mitigação |
|-------|---------------|---------|-----------|
| Migração JSONL → SQLite quebra sessões existentes | Média | Alto | Fase 0.3: adapter dual-write; migração lazy; backup automático |
| Polimorfismo `System.Text.Json` com AOT/Trim | Baixa | Médio | Usar `JsonSerializerContext` source generator (`.NET 8+`) |
| Event sourcing performance em sessões longas | Média | Médio | Snapshots periódicos; índice FTS; limpeza de eventos antigos |
| TUI TypeScript fora de sinc com contratos C# | Média | Alto | Script `bun run generate:contracts` a partir de `Contracts` (como OpenCode) |
| PTY/ConPTY multiplataforma instável | Baixa | Baixo | Opcional atrás de flag; `execute_shell` atual como fallback |
| Subagentes escrita paralela no workspace | Média | Alto | Fase 3: sandbox por sessão; worktrees para isolamento real (Fase 4) |
| Scope creep | Alta | Médio | Backlog frozen por fase; novos itens → próxima fase |

---

## 11. Próximos Passos Imediatos

1. **Confirmar este plano** — validar escopo, nomes de agentes (Builder/Plane/Researcher), cronograma
2. **Criar branch `arch/refactor-opencode-parity`** — base `main`
3. **Fase 0.1-0.3** — Estrutura de pastas, dependências, `SqliteSessionRepository` adapter
4. **Fase 0.4-0.8** — Contratos v2 com polimorfismo `[JsonPolymorphic]`, protocolo NDJSON estendido, schema TS gerado, migração SQLite, remover `SessionReady`
5. **Demo interna** — TUI conecta, sessão vazia funciona, zero regressão

---

## 12. Comandos Úteis

```bash
# Build completo
dotnet build PiCode.sln --configuration Release

# Testes
dotnet test --filter "FullyQualifiedName~Core" --logger "console;verbosity=detailed"
dotnet test --filter "FullyQualifiedName~Infrastructure"
dotnet test --filter "FullyQualifiedName~Host"

# TUI
cd src/Tui
bun install
bun run typecheck
bun run test
bun run build

# Gerar schema TS a partir de Contracts (script a criar)
bun run generate:contracts

# Migração SQLite
dotnet run --project src/Host -- --migrate

# Desenvolvimento TUI live (contra host local)
bun run dev:live
```

---

> **Nota:** Este plano substitui integralmente a versão anterior. Atualize `docs/BACKLOG.md` marcando itens conforme avançam as fases (mover de `⬜`/`⚠️` para `✅` na fase correspondente). Mantenha `docs/protocol-v1.md` sincronizado a cada novo comando/evento.
