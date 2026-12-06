// Executor de migrações SQLite — aplica schema versionado em startup.
using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Contracts.Constants;
using Core.Abstractions;

namespace Core.Persistence;

/// <summary>
/// Executa migrações SQLite idempotentes usando tabela schema_migrations.
/// </summary>
public sealed class MigrationRunner(
    IOptions<PersistenceSettings> settings,
    ILogger<MigrationRunner> logger) : IMigrationRunner
{
    private readonly string _dbPath = Path.Combine(settings.Value.Directory, "sessions.db");

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_dbPath}");
        await connection.OpenAsync(cancellationToken);

        await EnsureMigrationsTableAsync(connection, cancellationToken);
        await ApplyMigrationsAsync(connection, cancellationToken);
    }

    private static async Task EnsureMigrationsTableAsync(SqliteConnection connection, CancellationToken ct)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                applied_at INTEGER NOT NULL
            );
            """;
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private async Task ApplyMigrationsAsync(SqliteConnection connection, CancellationToken ct)
    {
        var applied = await GetAppliedVersionsAsync(connection, ct);
        var migrations = GetMigrations();

        foreach (var (version, name, sql) in migrations)
        {
            if (applied.Contains(version))
            {
                logger.LogDebug(Constants.Messages.LogMigrationAlreadyApplied, version, name);
                continue;
            }

            logger.LogInformation(Constants.Messages.LogMigrationApplying, version, name);
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync(ct);

            await RecordMigrationAsync(connection, version, name, ct);
            logger.LogInformation(Constants.Messages.LogMigrationApplied, version);
        }
    }

    private static async Task<HashSet<int>> GetAppliedVersionsAsync(SqliteConnection connection, CancellationToken ct)
    {
        var versions = new HashSet<int>();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT version FROM schema_migrations";
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            versions.Add(reader.GetInt32(0));
        }
        return versions;
    }

    private static async Task RecordMigrationAsync(SqliteConnection connection, int version, string name, CancellationToken ct)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "INSERT INTO schema_migrations (version, name, applied_at) VALUES ($v, $n, $t)";
        cmd.Parameters.AddWithValue("$v", version);
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$t", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static (int Version, string Name, string Sql)[] GetMigrations() => [
        (1, "InitialSchema", InitialSchemaSql),
        (2, "EventStoreAndInbox", EventStoreAndInboxSql),
        (3, "Fts5Index", Fts5IndexSql)
    ];

    // v1: Sessions table (projection of SessionInfo)
    private const string InitialSchemaSql = """
        CREATE TABLE IF NOT EXISTS sessions (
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
            outcome TEXT,
            created_at INTEGER NOT NULL,
            updated_at INTEGER NOT NULL,
            busy_at INTEGER,
            idle_at INTEGER,
            viewed_at INTEGER,
            archived_at INTEGER,
            title TEXT,
            location_id TEXT NOT NULL,
            location_directory TEXT NOT NULL,
            subpath TEXT,
            metadata_json TEXT,
            permissions_json TEXT,
            revert_json TEXT
        );
        CREATE INDEX IF NOT EXISTS idx_sessions_project ON sessions(project_id);
        CREATE INDEX IF NOT EXISTS idx_sessions_agent ON sessions(agent_id);
        CREATE INDEX IF NOT EXISTS idx_sessions_updated ON sessions(updated_at);
        """;

    // v2: Event store (append-only) + Inbox
    private const string EventStoreAndInboxSql = """
        CREATE TABLE IF NOT EXISTS session_events (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            session_id TEXT NOT NULL,
            seq INTEGER NOT NULL,
            type TEXT NOT NULL,
            payload_json TEXT NOT NULL,
            created_at INTEGER NOT NULL,
            UNIQUE(session_id, seq)
        );
        CREATE INDEX IF NOT EXISTS idx_session_events_session_seq ON session_events(session_id, seq);

        CREATE TABLE IF NOT EXISTS session_inbox (
            id TEXT PRIMARY KEY,
            session_id TEXT NOT NULL,
            type TEXT NOT NULL,
            payload_json TEXT NOT NULL,
            delivery TEXT NOT NULL,
            status TEXT NOT NULL,
            admitted_at INTEGER,
            delivered_at INTEGER,
            created_at INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS idx_session_inbox_session_status ON session_inbox(session_id, status);
        """;

    // v3: Messages projection + FTS5
    private const string Fts5IndexSql = """
        CREATE TABLE IF NOT EXISTS session_messages (
            id TEXT PRIMARY KEY,
            session_id TEXT NOT NULL,
            seq INTEGER NOT NULL,
            type TEXT NOT NULL,
            payload_json TEXT NOT NULL,
            created_at INTEGER NOT NULL,
            UNIQUE(session_id, seq)
        );
        CREATE INDEX IF NOT EXISTS idx_session_messages_session_seq ON session_messages(session_id, seq);

        CREATE VIRTUAL TABLE IF NOT EXISTS session_messages_fts USING fts5(
            session_id UNINDEXED,
            message_id UNINDEXED,
            type UNINDEXED,
            content,
            tokenize='porter unicode61'
        );
        """;
}

/// <summary>Interface para o executor de migrações.</summary>
public interface IMigrationRunner
{
    Task RunAsync(CancellationToken cancellationToken = default);
}



