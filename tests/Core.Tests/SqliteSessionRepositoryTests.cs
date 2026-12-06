// O adapter SQLite preserva integralmente o contrato do repositório JSON atual.
using NSubstitute;
using Contracts.Models;
using Core.Abstractions;
using Core.Persistence;
using Xunit;

namespace Core.Tests;

public class SqliteSessionRepositoryTests
{
    [Fact]
    public async Task Operations_DelegateToCurrentJsonRepository()
    {
        var jsonRepository = Substitute.For<ISessionRepository>();
        var sut = new SqliteSessionRepository(jsonRepository);
        var snapshot = SessionSnapshot.Create("s1", "modelo", "geral", "C:/temp", "main");
        var message = LegacySessionMessage.Create("user", "oi");
        var metadata = SessionMetadata.Create("s1", "modelo", "geral", "C:/temp", "main");
        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        jsonRepository.GetAsync(snapshot.Id, cancellationToken).Returns(snapshot);
        jsonRepository.ListAsync(cancellationToken).Returns([snapshot.Id]);
        jsonRepository.ListWithMetadataAsync(cancellationToken).Returns([metadata]);

        Assert.Same(snapshot, await sut.GetAsync(snapshot.Id, cancellationToken));
        await sut.SaveAsync(snapshot, cancellationToken);
        await sut.AppendAsync(snapshot.Id, message, metadata, cancellationToken);
        await sut.UpdateMetadataAsync(metadata, cancellationToken);
        Assert.Equal([snapshot.Id], await sut.ListAsync(cancellationToken));
        Assert.Equal([metadata], await sut.ListWithMetadataAsync(cancellationToken));
        await sut.DeleteAsync(snapshot.Id, cancellationToken);

        await jsonRepository.Received(1).GetAsync(snapshot.Id, cancellationToken);
        await jsonRepository.Received(1).SaveAsync(snapshot, cancellationToken);
        await jsonRepository.Received(1).AppendAsync(snapshot.Id, message, metadata, cancellationToken);
        await jsonRepository.Received(1).UpdateMetadataAsync(metadata, cancellationToken);
        await jsonRepository.Received(1).ListAsync(cancellationToken);
        await jsonRepository.Received(1).ListWithMetadataAsync(cancellationToken);
        await jsonRepository.Received(1).DeleteAsync(snapshot.Id, cancellationToken);
    }
}



