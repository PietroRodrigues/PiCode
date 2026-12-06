// Adaptador inicial para SQLite: o repositório JSON atual permanece como fonte canônica.
using Contracts.Models;
using Core.Abstractions;

namespace Core.Persistence;

/// <summary>
/// Reserva o ponto de entrada da persistência SQLite sem alterar o fluxo funcional existente.
/// Todas as operações são delegadas ao repositório JSON até a introdução do schema SQLite.
/// </summary>
public sealed class SqliteSessionRepository(ISessionRepository jsonRepository) : ISessionRepository
{
    public Task<SessionSnapshot?> GetAsync(string id, CancellationToken cancellationToken = default) =>
        jsonRepository.GetAsync(id, cancellationToken);

    public Task SaveAsync(SessionSnapshot snapshot, CancellationToken cancellationToken = default) =>
        jsonRepository.SaveAsync(snapshot, cancellationToken);

    public Task AppendAsync(
        string id,
        LegacySessionMessage message,
        SessionMetadata? metadata = null,
        CancellationToken cancellationToken = default) =>
        jsonRepository.AppendAsync(id, message, metadata, cancellationToken);

    public Task UpdateMetadataAsync(SessionMetadata metadata, CancellationToken cancellationToken = default) =>
        jsonRepository.UpdateMetadataAsync(metadata, cancellationToken);

    public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) =>
        jsonRepository.ListAsync(cancellationToken);

    public Task<IReadOnlyList<SessionMetadata>> ListWithMetadataAsync(CancellationToken cancellationToken = default) =>
        jsonRepository.ListWithMetadataAsync(cancellationToken);

    public Task DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        jsonRepository.DeleteAsync(id, cancellationToken);
}




