// Espelho TypeScript do contrato definido em docs/protocol-v1.md.
// Cada linha NDJSON é um envelope com v/id/correlationId/timestamp/type/payload.

export const PROTOCOL_VERSION = 1

export const COMMAND_TYPES = {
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
  configSet: "config_set"
} as const

export const EVENT_TYPES = {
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
  configResult: "config_result"
} as const

export const ERROR_CODES = {
  invalidMessage: "invalid_message",
  unsupportedVersion: "unsupported_version",
  emptyPrompt: "empty_prompt",
  unknownCommand: "unknown_command",
  toolDenied: "tool_denied",
  toolTimeout: "tool_timeout",
  llmFailure: "llm_failure",
  sessionFailure: "session_failure",
  internal: "internal"
} as const

export type CommandType = (typeof COMMAND_TYPES)[keyof typeof COMMAND_TYPES]
export type EventType = (typeof EVENT_TYPES)[keyof typeof EVENT_TYPES]

export interface Envelope<Type extends string = string, Payload = unknown> {
  v: number
  id: string
  correlationId: string
  timestamp: string
  type: Type
  payload: Payload
}

// ===== COMMAND PAYLOADS =====

export interface PromptSubmitPayload {
  text: string
  sessionId?: string | null
}

export interface InterruptTurnPayload {
  reason?: string | null
  sessionId?: string | null
}

export interface ToolDecisionPayload {
  toolRequestId: string
  approved: boolean
  reason?: string | null
}

export interface SessionSwitchPayload {
  sessionId: string
}

export interface SessionClearPayload {
  clearHistory?: boolean
  sessionId?: string | null
}

export interface SessionDeletePayload {
  sessionId: string
}

// NOVOS
export interface SessionForkPayload {
  sessionId: string
  beforeMessageId?: string | null
}

export interface SessionRenamePayload {
  sessionId: string
  title: string
}

export type CompactionReason = "auto" | "manual"

export interface SessionCompactPayload {
  sessionId: string
  reason?: CompactionReason
}

export interface SessionRevertStagePayload {
  sessionId: string
  messageId: string
  files?: boolean
}

export interface SessionRevertCommitPayload {
  sessionId: string
}

export interface SessionRevertClearPayload {
  sessionId: string
}

export interface ShellExecutePayload {
  sessionId: string
  command: string
  cwd?: string | null
}

export interface SkillActivatePayload {
  sessionId: string
  skillId: string
}

export interface AgentSwitchPayload {
  sessionId: string
  agentId: string
}

export interface ModelRefPayload {
  providerId: string
  id: string
  variant?: string | null
}

export interface ModelSwitchPayload {
  sessionId: string
  model: ModelRefPayload
}

export interface InboxCancelPayload {
  sessionId: string
  inboxId: string
}

export interface InboxSteerPayload {
  sessionId: string
  inboxId: string
  direction: string
}

export interface InboxQueuePayload {
  sessionId: string
  type: string
  payloadJson: string
}

export interface DoctorPayload {
  sessionId?: string | null
}

export interface SessionExportPayload {
  sessionId: string
  path?: string | null
}

export interface SessionImportPayload {
  path: string
  newSessionId?: string | null
}

export interface ConfigGetPayload {
  key: string
  sessionId?: string | null
}

export interface ConfigSetPayload {
  key: string
  value: string
  sessionId?: string | null
}

// ===== EVENT PAYLOADS =====

export interface SessionMetadataPayload {
  id: string
  model: string
  agent: string
  cwd: string
  branch: string
  createdAt: string
  updatedAt: string
  messageCount: number
  title?: string
}

export interface SessionListResultPayload {
  sessions: SessionMetadataPayload[]
}

export interface ContextUsagePayload {
  used: number
  limit: number
  percent: number
}

export interface SessionMessagePayload {
  role: string
  text: string
  timestamp: string
}

export interface SessionSnapshotPayload {
  id: string
  model: string
  agent: string
  cwd: string
  branch: string
  messages: SessionMessagePayload[]
  context: ContextUsagePayload
  updatedAt: string
}

export interface SessionSnapshotEventPayload {
  session: SessionSnapshotPayload
}

export interface StreamDeltaPayload {
  text: string
  final?: boolean
}

export interface ToolRequestPayload {
  toolRequestId: string
  name: string
  input: string
  risk: string
  requiresDecision: boolean
}

export interface ToolResultPayload {
  toolRequestId: string
  name: string
  ok: boolean
  text: string
}

export interface ErrorPayload {
  code: string
  message: string
}

// NOVOS
export interface SessionForkedEventPayload {
  sessionId: string
  forkedFromSessionId: string
  boundaryType: string
  boundaryMessageId: string
}

export interface SessionRenamedEventPayload {
  sessionId: string
  title: string
}

export interface CompactionStartedEventPayload {
  sessionId: string
  compactionId: string
  reason: CompactionReason
}

export interface CompactionCompletedEventPayload {
  sessionId: string
  compactionId: string
  summary: string
  model?: ModelRefPayload | null
  cost?: { cents: number } | null
  tokens?: { prompt: number; completion: number; total: number } | null
}

export interface CompactionFailedEventPayload {
  sessionId: string
  compactionId: string
  error: string
}

export interface RevertStagedEventPayload {
  sessionId: string
  messageId: string
  files: boolean
}

export interface RevertCommittedEventPayload {
  sessionId: string
}

export interface RevertClearedEventPayload {
  sessionId: string
}

export interface ShellStartedEventPayload {
  sessionId: string
  shellId: string
  command: string
}

export interface ShellOutputEventPayload {
  sessionId: string
  shellId: string
  stdout: string
  stderr: string
}

export interface ShellEndedEventPayload {
  sessionId: string
  shellId: string
  exitCode: number
}

export interface SkillActivatedEventPayload {
  sessionId: string
  skillId: string
  skillName: string
}

export interface AgentSwitchedEventPayload {
  sessionId: string
  agentId: string
  previousAgentId?: string | null
}

export interface ModelSwitchedEventPayload {
  sessionId: string
  model: ModelRefPayload
  previousModel?: ModelRefPayload | null
}

export interface InboxAdmittedEventPayload {
  sessionId: string
  inboxId: string
  type: string
}

export interface InboxDeliveredEventPayload {
  sessionId: string
  inboxId: string
}

export interface InboxCancelledEventPayload {
  sessionId: string
  inboxId: string
}

export interface ThoughtEventPayload {
  sessionId: string
  text: string
}

export interface DoctorResultEventPayload {
  sessionId: string
  report: string
}

export interface SessionExportedEventPayload {
  sessionId: string
  path: string
}

export interface SessionImportedEventPayload {
  sessionId: string
  importedFrom: string
}

export interface ConfigResultEventPayload {
  sessionId: string
  key: string
  value?: string | null
}

// ===== UNION TYPES =====

export type CommandEnvelope =
  | Envelope<"prompt_submit", PromptSubmitPayload>
  | Envelope<"interrupt_turn", InterruptTurnPayload>
  | Envelope<"tool_decision", ToolDecisionPayload>
  | Envelope<"session_switch", SessionSwitchPayload>
  | Envelope<"session_clear", SessionClearPayload>
  | Envelope<"session_list", Record<string, never>>
  | Envelope<"session_delete", SessionDeletePayload>
  | Envelope<"session_fork", SessionForkPayload>
  | Envelope<"session_rename", SessionRenamePayload>
  | Envelope<"session_compact", SessionCompactPayload>
  | Envelope<"session_revert_stage", SessionRevertStagePayload>
  | Envelope<"session_revert_commit", SessionRevertCommitPayload>
  | Envelope<"session_revert_clear", SessionRevertClearPayload>
  | Envelope<"shell_execute", ShellExecutePayload>
  | Envelope<"skill_activate", SkillActivatePayload>
  | Envelope<"agent_switch", AgentSwitchPayload>
  | Envelope<"model_switch", ModelSwitchPayload>
  | Envelope<"inbox_cancel", InboxCancelPayload>
  | Envelope<"inbox_steer", InboxSteerPayload>
  | Envelope<"inbox_queue", InboxQueuePayload>
  | Envelope<"doctor", DoctorPayload>
  | Envelope<"session_export", SessionExportPayload>
  | Envelope<"session_import", SessionImportPayload>
  | Envelope<"config_get", ConfigGetPayload>
  | Envelope<"config_set", ConfigSetPayload>

export type EventEnvelope =
  | Envelope<"session_snapshot", SessionSnapshotEventPayload>
  | Envelope<"stream_delta", StreamDeltaPayload>
  | Envelope<"tool_request", ToolRequestPayload>
  | Envelope<"tool_result", ToolResultPayload>
  | Envelope<"context_metrics", ContextUsagePayload>
  | Envelope<"error_event", ErrorPayload>
  | Envelope<"session_list_result", SessionListResultPayload>
  | Envelope<"session_delete_result", SessionDeletePayload>
  | Envelope<"session_forked", SessionForkedEventPayload>
  | Envelope<"session_renamed", SessionRenamedEventPayload>
  | Envelope<"compaction_started", CompactionStartedEventPayload>
  | Envelope<"compaction_completed", CompactionCompletedEventPayload>
  | Envelope<"compaction_failed", CompactionFailedEventPayload>
  | Envelope<"revert_staged", RevertStagedEventPayload>
  | Envelope<"revert_committed", RevertCommittedEventPayload>
  | Envelope<"revert_cleared", RevertClearedEventPayload>
  | Envelope<"shell_started", ShellStartedEventPayload>
  | Envelope<"shell_output", ShellOutputEventPayload>
  | Envelope<"shell_ended", ShellEndedEventPayload>
  | Envelope<"skill_activated", SkillActivatedEventPayload>
  | Envelope<"agent_switched", AgentSwitchedEventPayload>
  | Envelope<"model_switched", ModelSwitchedEventPayload>
  | Envelope<"inbox_admitted", InboxAdmittedEventPayload>
  | Envelope<"inbox_delivered", InboxDeliveredEventPayload>
  | Envelope<"inbox_cancelled", InboxCancelledEventPayload>
  | Envelope<"thought", ThoughtEventPayload>
  | Envelope<"doctor_result", DoctorResultEventPayload>
  | Envelope<"session_exported", SessionExportedEventPayload>
  | Envelope<"session_imported", SessionImportedEventPayload>
  | Envelope<"config_result", ConfigResultEventPayload>

export type ProtocolMessage = CommandEnvelope | EventEnvelope

export function createEnvelope<Type extends string, Payload>(
  type: Type,
  payload: Payload,
  correlationId = "",
  id: string = crypto.randomUUID()
): Envelope<Type, Payload> {
  return {
    v: PROTOCOL_VERSION,
    id,
    correlationId,
    timestamp: new Date().toISOString(),
    type,
    payload
  }
}

export function encodeCommand<Type extends CommandType, Payload>(
  type: Type,
  payload: Payload,
  correlationId = ""
): string {
  return JSON.stringify(createEnvelope(type, payload, correlationId))
}

export function createErrorEvent(
  code: string,
  message: string,
  correlationId = ""
): EventEnvelope {
  return createEnvelope(EVENT_TYPES.errorEvent, { code, message }, correlationId)
}

export function parseEnvelope(line: string): ProtocolMessage {
  let value: unknown

  try {
    value = JSON.parse(line)
  } catch {
    throw new Error("Linha NDJSON não é um JSON válido.")
  }

  if (typeof value !== "object" || value === null || Array.isArray(value)) {
    throw new Error("Mensagem NDJSON deve ser um objeto.")
  }

  const envelope = value as Record<string, unknown>

  if (envelope.v !== PROTOCOL_VERSION) {
    throw new Error(`Versão do protocolo não suportada: ${String(envelope.v)}.`)
  }

  if (
    typeof envelope.id !== "string" ||
    typeof envelope.correlationId !== "string" ||
    typeof envelope.timestamp !== "string" ||
    typeof envelope.type !== "string"
  ) {
    throw new Error("Envelope incompleto: id/correlationId/timestamp/type são obrigatórios.")
  }

  if (typeof envelope.payload !== "object" || envelope.payload === null) {
    throw new Error("Envelope sem payload.")
  }

  const known = new Set<string>([...Object.values(COMMAND_TYPES), ...Object.values(EVENT_TYPES)])
  if (!known.has(envelope.type)) {
    throw new Error(`Tipo desconhecido: ${envelope.type}.`)
  }

  return envelope as unknown as ProtocolMessage
}

