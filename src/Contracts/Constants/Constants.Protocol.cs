// Parte da fonte única de literais compartilhados por Contracts, Core, Infrastructure e Harness.
namespace Contracts.Constants;

public static partial class Constants
{

    /// <summary>Argumentos e comandos passados aos processos.</summary>
    // Origem: argumentos de processos externos
    // Finalidade: comandos, flags e sinais repassados ao Ollama/bun/git.
    public static class Commands
    {
        public const string OllamaServe = "serve";
        public const string BunInstall = "install";
        public const string BunFrozenLockfile = "--frozen-lockfile";
        public const string BunRun = "run";
        public const string GitCurrentBranch = "rev-parse --abbrev-ref HEAD";
    }

    /// <summary>Chaves, valores e formatos do payload JSON.</summary>
    // Origem: envelopes NDJSON e schemas de ferramentas
    // Finalidade: chaves e valores usados na serialização.
    public static class Json
    {
        public const char ObjectStart = '{';
        public const string EmptyObject = "{}";
        public const string EmptyToolSchema = "{\"type\":\"object\",\"properties\":{}}";
        public const string Response = "response";
        public const string Done = "done";
        public const string PromptEvalCount = "prompt_eval_count";
        public const string EvalCount = "eval_count";
        public const string Message = "message";
        public const string Content = "content";
        public const string ToolCalls = "tool_calls";
        public const string Function = "function";
        public const string Arguments = "arguments";
        public const string Role = "role";
        public const string Name = "name";
        public const string Id = "id";
        public const string Type = "type";
        public const string ToolCallId = "tool_call_id";
        public const string Path = "path";
        public const string FilePath = "filePath";
        public const string File = "file";
        public const string Offset = "offset";
        public const string Limit = "limit";
        public const string Depth = "depth";
        public const string Pattern = "pattern";
        public const string Operation = "operation";
        public const string OldText = "old_text";
        public const string NewText = "new_text";
        public const string StartLine = "start_line";
        public const string EndLine = "end_line";
        public const string NewContent = "new_content";
        public const string Overwrite = "overwrite";
        public const string MaxBytes = "maxBytes";
        public const string NotFoundMarker = "not found";
        public const string Model = "model";
        public const string ModelInfo = "modelinfo";
        public const string ContextLengthSuffix = ".context_length";
        public static readonly string[] PathPropertyNames = [Path, FilePath, File];

        // Session.Info properties
        public const string ProviderId = "providerId";
        public const string Variant = "variant";
        public const string Directory = "directory";
        public const string Key = "key";
        public const string Value = "value";
        public const string Tool = "tool";
        public const string Agent = "agent";
        public const string Action = "action";
        public const string Resource = "resource";
        public const string Decision = "decision";
        public const string Rules = "rules";
        public const string MessageId = "messageId";
        public const string Files = "files";
        public const string Stage = "stage";
        public const string Cents = "cents";
        public const string Prompt = "prompt";
        public const string Completion = "completion";
        public const string Total = "total";
        public const string Created = "created";
        public const string Updated = "updated";
        public const string Busy = "busy";
        public const string Idle = "idle";
        public const string Viewed = "viewed";
        public const string Archived = "archived";
        public const string Boundary = "boundary";
        public const string SessionId = "sessionId";
        public const string ParentId = "parentId";
        public const string Fork = "fork";
        public const string ProjectId = "projectId";
        public const string AgentId = "agentId";
        // Model already defined above at line 57
        public const string Cost = "cost";
        public const string Tokens = "tokens";
        public const string Outcome = "outcome";
        public const string Time = "time";
        public const string Title = "title";
        public const string Location = "location";
        public const string Subpath = "subpath";
        public const string Metadata = "metadata";
        public const string Permissions = "permissions";
        public const string Revert = "revert";

        // Session.Message properties
        public const string Text = "text";
        public const string Agents = "agents";
        public const string Skills = "skills";
        // Content already defined above at line 32
        public const string Snapshot = "snapshot";
        public const string Finish = "finish";
        public const string RawFinish = "rawFinish";
        public const string Native = "native";
        public const string Error = "error";
        public const string Retry = "retry";
        public const string Reasoning = "reasoning";
        public const string Executed = "executed";
        public const string State = "state";
        public const string Input = "input";
        public const string InputStructured = "inputStructured";
        public const string Status = "status";
        public const string StartSnapshotId = "startSnapshotId";
        public const string EndSnapshotId = "endSnapshotId";
        public const string Attempt = "attempt";
        public const string At = "at";
        public const string FirstToken = "firstToken";
        public const string Streamed = "streamed";
        public const string Completed = "completed";
        public const string PreviousAgent = "previousAgent";
        public const string PreviousModel = "previousModel";
        public const string Previous = "previous";
        public const string Description = "description";
        public const string SkillId = "skillId";
        public const string SkillName = "skillName";
        public const string ShellId = "shellId";
        public const string Command = "command";
        public const string ExitCode = "exitCode";
        public const string Output = "output";
        public const string Stdout = "stdout";
        public const string Stderr = "stderr";
        public const string Ran = "ran";
        public const string Summary = "summary";
        public const string Reason = "reason";
        public const string Direction = "direction";
        public const string PayloadJson = "payloadJson";
        public const string Code = "code";

        public const string ReadFileDescription =
            "Lê um arquivo de texto dentro do workspace, com paginação opcional por linha e limite de bytes.";

        public const string ReadFileSchema = """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string", "description": "Caminho relativo à raiz do workspace." },
                "offset": { "type": "integer", "minimum": 0, "default": 0 },
                "limit": { "type": "integer", "minimum": 1, "maximum": 500, "default": 200 },
                "maxBytes": { "type": "integer", "minimum": 256 }
              },
              "required": ["path"]
            }
            """;

        public const string ListDirectoryDescription =
            "Lista arquivos e pastas do workspace, com profundidade e glob opcionais.";

        public const string ListDirectorySchema = """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string", "description": "Caminho relativo à raiz do workspace." },
                "depth": { "type": "integer", "minimum": 0, "maximum": 3, "default": 1 },
                "pattern": { "type": "string", "description": "Glob simples (* e ?) aplicado aos nomes." }
              },
              "required": []
            }
            """;

        public const string EditFileDescription =
            "Edita arquivos do workspace: substitui texto, substitui linhas ou cria um arquivo.";

        public const string EditFileSchema = """
            {
              "type": "object",
              "properties": {
                "path": { "type": "string", "description": "Caminho relativo à raiz do workspace." },
                "operation": {
                  "type": "string",
                  "enum": ["replace_text", "replace_lines", "create_file"],
                  "default": "replace_text"
                },
                "old_text": { "type": "string" },
                "new_text": { "type": "string" },
                "start_line": { "type": "integer", "minimum": 1 },
                "end_line": { "type": "integer", "minimum": 1 },
                "new_content": { "type": "string" },
                "content": { "type": "string" },
                "overwrite": { "type": "boolean", "default": false }
              },
              "required": ["path"]
            }
            """;
    }

    /// <summary>Papéis das mensagens enviadas ao modelo.</summary>
    // Origem: contrato de mensagens do modelo
    // Finalidade: papéis aceitos em system/user/assistant/tool.
    public static class Roles
    {
        public const string System = "system";
        public const string User = "user";
        public const string Assistant = "assistant";
        public const string Tool = "tool";
    }

    /// <summary>Strings de protocolo ainda não centralizadas em Contracts.Protocol.</summary>
    // Origem: ponte Host/TUI e parsing de argumentos
    // Finalidade: separadores, flags e marcadores do protocolo.
    public static class Protocol
    {
        public const string PipeSeparator = "|";
        public const string EditArrow = "=>";
        public const string ClearReason = "clear";
        public const string ShutdownReason = "shutdown";
        public const string TrueValue = "1";
        public const string FalseValue = "0";
        public const string TrueWord = "true";
        public const string FalseWord = "false";
        public const string BridgeFlag = "--bridge";
        public const string BridgeFlagPrefix = "--bridge=";
        public const string BridgeTransportStdio = "stdio";
        public const string ServeFlag = "--serve";
        public const string InspectorFlagPrefix = "--inspect=";
        public const string HostLogPrefix = "[PiCode] ";
        public const string UnknownBranch = "—";
        public const string NotSetValue = "<não definido>";
        public const string AttemptsSeparator = "; ";
        public const char LineFeed = '\n';
        public const char CarriageReturn = '\r';
        public const char Space = ' ';
    }
}





