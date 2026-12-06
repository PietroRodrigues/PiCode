// Persistência de histórico e checkpoints de sessão, sem depender de I/O no domínio.
using Contracts.Models;

namespace Core.Abstractions;

public interface ISessionRepository
{
    /// <summary>Carrega o snapshot completo (transcript + metadados) ou o legado .json.</summary>
    Task<SessionSnapshot?> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Reescreve o estado completo (transcript + metadados). Usado em clear/switch.</summary>
    Task SaveAsync(SessionSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>Adiciona uma mensagem ao transcript e atualiza metadados atomicamente.</summary>
    Task AppendAsync(string id, LegacySessionMessage message, SessionMetadata? metadata = null, CancellationToken cancellationToken = default);

    /// <summary>Atualiza apenas os metadados, sem adicionar mensagem ao transcript.</summary>
    Task UpdateMetadataAsync(SessionMetadata metadata, CancellationToken cancellationToken = default);

    /// <summary>Lista ids de sessões existentes (novo layout + legado).</summary>
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Lista metadados das sessões existentes.</summary>
    Task<IReadOnlyList<SessionMetadata>> ListWithMetadataAsync(CancellationToken cancellationToken = default);

    /// <summary>Exclui permanentemente a sessão, incluindo formatos estruturado e legado.</summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}




