# Protocolo NDJSON v1

Contrato exclusivo entre `src/Tui` e `PiCode`, independente do transporte.

- **Framing:** uma mensagem JSON por linha (`\n`), UTF-8, em qualquer transporte.
- **Transportes:** `--bridge stdio` (stdin/stdout do subprocesso) ou serviço local TCP
  em loopback (`--serve`). O envelope, comandos e eventos são idênticos nos dois.
- **stdout do host (stdio):** somente NDJSON. Logs vão para `artifacts/debug/pi-host.log`.
- **stderr do host:** diagnósticos de emergência; a TUI não o desenha na tela.
- **Linhas corrompidas:** descartadas; o host responde com `error_event` (`invalid_message`).
- **Tamanho máximo por linha:** 1 MiB no host.
- **Ordem:** eventos de um mesmo `correlationId` chegam em ordem; turnos diferentes podem intercalar, mas o agente executa um por vez.

## Transporte e topologia

| Modo | Uso | Ciclo de vida |
|---|---|---|
| `--bridge stdio` | Fallback da TUI, testes e CI | O backend nasce e morre com a TUI (subprocesso). |
| `--serve` | Serviço local desacoplado | Ouve em loopback, uma conexão ativa por vez. |

No modo supervisor (F5), o `PiRuntime` inicia `--serve`, espera o endpoint ficar vivo
e só então inicia a TUI Bun com `PI_HOST_ENDPOINT` apontando para o registro. Ao sair,
o supervisor pede o encerramento gracioso do serviço (EOF no stdin) e remove o endpoint.

- **Endpoint:** `.pi-harness/runtime/host.json` (ou `PI_HOST_ENDPOINT`), com `pid`,
  `host`, `porta`, `token`, `workspace` e `startedAt`. A escrita é atômica e só o dono
  do token remove o arquivo.
- **Lock atômico:** `host.json.lock` (aberto sem compartilhamento, excluído no fechamento)
  impede duas instâncias simultâneas mesmo antes do endpoint ser escrito.
- **Porta:** efêmera por padrão (`Service.Port = 0`); `PI_HOST_PORT` permite fixar para
  inspeção local. O serviço recusa `host` fora de loopback.
- **Fallback:** sem endpoint legível, a TUI inicia o backend em stdio como antes. Se o
  endpoint existir mas recusar a conexão inicial, a TUI também cai para stdio.
- **Uma instância:** um segundo `--serve` com o endpoint vivo encerra com código 0 e
  preserva a primeira instância.
- **Desconexão:** ao fechar o socket a TUI envia `interrupt_turn` (quando há turno ativo);
  o serviço cancela o turno e publica o snapshot final antes de aceitar novo cliente.

## Envelope

```json
{
  "v": 1,
  "id": "0e7f1f...",
  "correlationId": "b1a2c3...",
  "timestamp": "2026-11-24T12:34:56.789Z",
  "type": "stream_delta",
  "payload": { "text": "Olá", "final": false }
}
```

| Campo | Tipo | Descrição |
|---|---|---|
| `v` | `int` | Versão do protocolo. Atual: `1`. |
| `id` | `string` | Identificador único da mensagem. |
| `correlationId` | `string` | Identificador do turno/ação. Vazio para eventos de sessão. |
| `timestamp` | `string` | ISO-8601 em UTC. |
| `type` | `string` | Nome do comando ou evento. |
| `payload` | `object` | Objeto tipado conforme `type`. |

## Comandos (TUI → Host)

| `type` | Payload | Efeito |
|---|---|---|
| `prompt_submit` | `{ text, sessionId? }` | Inicia um turno. `correlationId` identifica a resposta. |
| `interrupt_turn` | `{ reason?, sessionId? }` | Cancela o turno da sessão indicada. Sem ID, mantém compatibilidade e cancela os turnos ativos. |
| `tool_decision` | `{ toolRequestId, approved, reason? }` | Responde a um `tool_request` pendente. Sem resposta em 30 s = negação. |
| `session_switch` | `{ sessionId }` | Carrega/cria sessão e publica `session_snapshot`. |
| `session_clear` | `{ clearHistory?, sessionId? }` | Limpa o histórico da sessão indicada e publica `session_snapshot`. |
| `session_list` | `{}` | Lista os metadados das sessões salvas e responde com `session_list_result`. |
| `session_delete` | `{ sessionId }` | Exclui permanentemente a sessão salva e responde com `session_delete_result`. |
| `session_fork` | `{ sessionId, beforeMessageId? }` | Cria nova sessão a partir de uma mensagem anterior (fork). |
| `session_rename` | `{ sessionId, title }` | Renomeia a sessão (atualiza título). |
| `session_compact` | `{ sessionId, reason? }` | Inicia compactação do histórico da sessão (`auto` ou `manual`). |
| `session_revert_stage` | `{ sessionId, messageId, files? }` | Prepara reversão para uma mensagem (staging). |
| `session_revert_commit` | `{ sessionId }` | Confirma reversão preparada. |
| `session_revert_clear` | `{ sessionId }` | Descarta reversão preparada. |
| `shell_execute` | `{ sessionId, command, cwd? }` | Executa comando shell na sessão. |
| `skill_activate` | `{ sessionId, skillId }` | Ativa uma skill na sessão. |
| `agent_switch` | `{ sessionId, agentId }` | Troca o agente da sessão. |
| `model_switch` | `{ sessionId, model: { providerId, id, variant? } }` | Troca o modelo da sessão. |
| `inbox_cancel` | `{ sessionId, inboxId }` | Cancela item na inbox. |
| `inbox_steer` | `{ sessionId, inboxId, direction }` | Direciona item na inbox. |
| `inbox_queue` | `{ sessionId, type, payloadJson }` | Enfileira item na inbox. |
| `doctor` | `{ sessionId? }` | Executa diagnóstico do sistema. |
| `session_export` | `{ sessionId, path? }` | Exporta sessão para arquivo. |
| `session_import` | `{ path, newSessionId? }` | Importa sessão de arquivo. |
| `config_get` | `{ key, sessionId? }` | Obtém valor de configuração. |
| `config_set` | `{ key, value, sessionId? }` | Define valor de configuração. |

`session_switch` com um ID ainda não salvo cria uma sessão vazia em memória e publica o snapshot correspondente; nenhuma pasta ou arquivo é criado até o primeiro `prompt_submit`. Turnos e snapshots são isolados por `sessionId`.

### Payloads dos novos comandos (Fases 1-4)

#### `session_fork`
```json
{
  "sessionId": "sessao-original",
  "beforeMessageId": "msg-123"
}
```

#### `session_rename`
```json
{
  "sessionId": "sessao-1",
  "title": "Novo título da sessão"
}
```

#### `session_compact`
```json
{
  "sessionId": "sessao-1",
  "reason": "manual"
}
```

#### `session_revert_stage`
```json
{
  "sessionId": "sessao-1",
  "messageId": "msg-789",
  "files": true
}
```

#### `session_revert_commit`
```json
{
  "sessionId": "sessao-1"
}
```

#### `session_revert_clear`
```json
{
  "sessionId": "sessao-1"
}
```

#### `shell_execute`
```json
{
  "sessionId": "sessao-1",
  "command": "dotnet build",
  "cwd": "C:/projetos/PiCode"
}
```

#### `skill_activate`
```json
{
  "sessionId": "sessao-1",
  "skillId": "code-review"
}
```

#### `agent_switch`
```json
{
  "sessionId": "sessao-1",
  "agentId": "especialista"
}
```

#### `model_switch`
```json
{
  "sessionId": "sessao-1",
  "model": {
    "providerId": "ollama",
    "id": "qwen2.5:7b",
    "variant": null
  }
}
```

#### `inbox_cancel`
```json
{
  "sessionId": "sessao-1",
  "inboxId": "inbox-123"
}
```

#### `inbox_steer`
```json
{
  "sessionId": "sessao-1",
  "inboxId": "inbox-123",
  "direction": "next"
}
```

#### `inbox_queue`
```json
{
  "sessionId": "sessao-1",
  "type": "user_input",
  "payloadJson": "{\"text\": \"continua a análise\"}"
}
```

#### `doctor`
```json
{
  "sessionId": "sessao-1"
}
```

#### `session_export`
```json
{
  "sessionId": "sessao-1",
  "path": "/tmp/sessao-1.json"
}
```

#### `session_import`
```json
{
  "path": "/tmp/sessao-1.json",
  "newSessionId": "sessao-importada"
}
```

#### `config_get`
```json
{
  "key": "model.temperature",
  "sessionId": "sessao-1"
}
```

#### `config_set`
```json
{
  "key": "model.temperature",
  "value": "0.7",
  "sessionId": "sessao-1"
}
```

## Eventos (Host → TUI)

| `type` | Payload | Quando |
|---|---|---|
| `session_snapshot` | `{ session: SessionSnapshot }` | Ao iniciar, trocar/limpar sessão e ao fim de cada turno. |
| `stream_delta` | `{ text, final? }` | Token a token; `final: true` fecha o turno. |
| `tool_request` | `{ toolRequestId, name, input, risk, requiresDecision }` | Antes de executar ferramenta. |
| `tool_result` | `{ toolRequestId, name, ok, text }` | Depois da execução ou da negação. |
| `context_metrics` | `{ used, limit, percent }` | Antes da chamada ao modelo e a cada chunk com contagem. |
| `error_event` | `{ code, message }` | Falha de parsing, comando, modelo, sessão ou ferramenta. |
| `session_list_result` | `{ sessions: SessionMetadata[] }` | Resposta a `session_list`, na ordem do repositório. |
| `session_delete_result` | `{ sessionId }` | Confirma a exclusão permanente pedida por `session_delete`. |
| `session_forked` | `{ sessionId, forkedFromSessionId, boundaryType, boundaryMessageId }` | Sessão criada via fork. |
| `session_renamed` | `{ sessionId, title }` | Sessão renomeada. |
| `compaction_started` | `{ sessionId, compactionId, reason }` | Compactação iniciada. |
| `compaction_completed` | `{ sessionId, compactionId, summary, model?, cost?, tokens? }` | Compactação concluída com sucesso. |
| `compaction_failed` | `{ sessionId, compactionId, error }` | Compactação falhou. |
| `revert_staged` | `{ sessionId, messageId, files }` | Reversão preparada (staged). |
| `revert_committed` | `{ sessionId }` | Reversão confirmada. |
| `revert_cleared` | `{ sessionId }` | Reversão descartada. |
| `shell_started` | `{ sessionId, shellId, command }` | Shell iniciado. |
| `shell_output` | `{ sessionId, shellId, stdout, stderr }` | Saída do shell (stdout/stderr). |
| `shell_ended` | `{ sessionId, shellId, exitCode }` | Shell finalizado. |
| `skill_activated` | `{ sessionId, skillId, skillName }` | Skill ativada. |
| `agent_switched` | `{ sessionId, agentId, previousAgentId? }` | Agente trocado. |
| `model_switched` | `{ sessionId, model, previousModel? }` | Modelo trocado. |
| `inbox_admitted` | `{ sessionId, inboxId, type }` | Item admitido na inbox. |
| `inbox_delivered` | `{ sessionId, inboxId }` | Item entregue da inbox. |
| `inbox_cancelled` | `{ sessionId, inboxId }` | Item cancelado na inbox. |
| `thought` | `{ sessionId, text }` | Pensamento do agente (streaming de raciocínio). |
| `doctor_result` | `{ sessionId, report }` | Resultado do diagnóstico. |
| `session_exported` | `{ sessionId, path }` | Sessão exportada. |
| `session_imported` | `{ sessionId, importedFrom }` | Sessão importada. |
| `config_result` | `{ sessionId, key, value? }` | Resultado de config get/set. |

### `SessionSnapshot`

```json
{
  "id": "default",
  "model": "qwen3.8-2b-local",
  "agent": "geral",
  "cwd": "C:/projetos/PiCode",
  "branch": "main",
  "messages": [
    { "role": "user", "text": "leia a.txt", "timestamp": "..." },
    {
      "role": "assistant",
      "text": "",
      "timestamp": "...",
      "tool_calls": [
        { "id": "call-1", "name": "read_file", "arguments": "{\"path\":\"a.txt\"}" }
      ]
    },
    { "role": "tool", "text": "conteudo", "timestamp": "...", "tool_call_id": "call-1" },
    { "role": "assistant", "text": "Resposta final", "timestamp": "..." }
  ],
  "context": { "used": 10, "limit": 32768, "percent": 0.03 },
  "updatedAt": "2026-11-24T12:34:56.789Z"
}
```

> `tool_calls` e `tool_call_id` são opcionais e só aparecem quando o turno usou ferramentas. Snapshots antigos sem esses campos continuam válidos; uma mensagem `tool` sem `tool_call_id` correspondente não é reenviada ao modelo.

### `SessionMetadata` (`session_list_result`)

```json
{
  "sessions": [
    {
      "id": "default",
      "model": "qwen3.8-2b-local",
      "agent": "geral",
      "cwd": "C:/projetos/PiCode",
      "branch": "main",
      "createdAt": "2026-12-02T10:00:00.000Z",
      "updatedAt": "2026-12-02T10:30:00.000Z",
      "messageCount": 12,
      "title": "Trecho da primeira mensagem"
    }
  ]
}
```

> A lista inclui sessões do layout novo e sessões legadas em `<id>.json`.

### Payloads dos novos eventos (Fases 1-4)

#### `session_forked`
```json
{
  "sessionId": "nova-sessao",
  "forkedFromSessionId": "sessao-original",
  "boundaryType": "message",
  "boundaryMessageId": "msg-123"
}
```

#### `session_renamed`
```json
{
  "sessionId": "sessao-1",
  "title": "Novo título da sessão"
}
```

#### `compaction_started`
```json
{
  "sessionId": "sessao-1",
  "compactionId": "comp-456",
  "reason": "manual"
}
```

#### `compaction_completed`
```json
{
  "sessionId": "sessao-1",
  "compactionId": "comp-456",
  "summary": "Resumo da conversa...",
  "model": { "providerId": "ollama", "id": "qwen2.5:7b", "variant": null },
  "cost": { "cents": 0 },
  "tokens": { "prompt": 1000, "completion": 500, "total": 1500 }
}
```

#### `compaction_failed`
```json
{
  "sessionId": "sessao-1",
  "compactionId": "comp-456",
  "error": "Falha ao chamar modelo de sumarização"
}
```

#### `revert_staged`
```json
{
  "sessionId": "sessao-1",
  "messageId": "msg-789",
  "files": true
}
```

#### `revert_committed`
```json
{
  "sessionId": "sessao-1"
}
```

#### `revert_cleared`
```json
{
  "sessionId": "sessao-1"
}
```

#### `shell_started`
```json
{
  "sessionId": "sessao-1",
  "shellId": "shell-abc",
  "command": "ls -la"
}
```

#### `shell_output`
```json
{
  "sessionId": "sessao-1",
  "shellId": "shell-abc",
  "stdout": "arquivo1.txt\narquivo2.txt\n",
  "stderr": ""
}
```

#### `shell_ended`
```json
{
  "sessionId": "sessao-1",
  "shellId": "shell-abc",
  "exitCode": 0
}
```

#### `skill_activated`
```json
{
  "sessionId": "sessao-1",
  "skillId": "code-review",
  "skillName": "Code Review"
}
```

#### `agent_switched`
```json
{
  "sessionId": "sessao-1",
  "agentId": "especialista",
  "previousAgentId": "geral"
}
```

#### `model_switched`
```json
{
  "sessionId": "sessao-1",
  "model": { "providerId": "ollama", "id": "qwen2.5:7b", "variant": null },
  "previousModel": { "providerId": "ollama", "id": "qwen2.5:3b", "variant": null }
}
```

#### `inbox_admitted`
```json
{
  "sessionId": "sessao-1",
  "inboxId": "inbox-123",
  "type": "user_input"
}
```

#### `inbox_delivered`
```json
{
  "sessionId": "sessao-1",
  "inboxId": "inbox-123"
}
```

#### `inbox_cancelled`
```json
{
  "sessionId": "sessao-1",
  "inboxId": "inbox-123"
}
```

#### `thought`
```json
{
  "sessionId": "sessao-1",
  "text": "Analisando a estrutura do código..."
}
```

#### `doctor_result`
```json
{
  "sessionId": "sessao-1",
  "report": "Diagnóstico completo: todas as dependências OK."
}
```

#### `session_exported`
```json
{
  "sessionId": "sessao-1",
  "path": "/tmp/sessao-1.json"
}
```

#### `session_imported`
```json
{
  "sessionId": "sessao-nova",
  "importedFrom": "/tmp/sessao-1.json"
}
```

#### `config_result`
```json
{
  "sessionId": "sessao-1",
  "key": "model.temperature",
  "value": "0.7"
}
```

## Persistência estruturada

A persistência em disco usa dois arquivos por sessão, separados do envelope de protocolo:

| Arquivo | Conteúdo |
|---|---|
| `.pi-harness/sessions/<id>/transcript.jsonl` | Mensagens append-only (uma linha JSON por `SessionMessage`). |
| `.pi-harness/sessions/<id>/metadata.json` | Metadados atômicos (`SessionMetadata`: id, model, agent, cwd, branch, timestamps, messageCount e title). |

O transcript é tolerante a linha final corrompida (ex.: crash durante escrita). O `SessionSnapshot` é reconstruído a partir do transcript + metadados na inicialização. Sessões legadas em `.pi-harness/sessions/<id>.json` continuam sendo lidas.

## Códigos de erro

| Código | Significado |
|---|---|
| `invalid_message` | JSON inválido, envelope incompleto ou linha grande demais. |
| `unsupported_version` | `v` diferente de `1`. |
| `empty_prompt` | `text` vazio. |
| `unknown_command` | `type` não reconhecido. |
| `tool_denied` | Política de sandbox negou a ferramenta. |
| `tool_timeout` | Ferramenta excedeu o tempo limite. |
| `llm_failure` | Falha ao chamar o Ollama. |
| `session_failure` | Falha ao carregar/salvar snapshot. |
| `internal` | Erro não previsto. |

## Cancelamento e aprovação

1. `Esc` ou `Ctrl+C` durante a geração envia `interrupt_turn` com o `correlationId` ativo.
2. O host cancela o `CancellationToken` do turno, emite `stream_delta(final: true)` e publica o snapshot.
3. Deltas posteriores ao cancelamento são ignorados pela TUI; o `final` ainda fecha a bolha e marca `[cancelado]`.
4. Ferramentas `Write`/`Shell` emitem `tool_request` com `requiresDecision: true`. A TUI responde `Y`/`N`; timeout ou desconexão = negação.
5. `Ctrl+C` sem turno ativo encerra a TUI, o backend e a árvore de processos com saída `0`.

