using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Import;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Import;

[Trait("Phase", "P13")]
public sealed class ClientImportTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DryRun_InvalidPhoneRow_ReportsRowNumberAndWritesNothing()
    {
        var clients = new FakeClientRepository();
        var uow = new FakeUnitOfWork();
        var reader = new StubImportSpreadsheetReader
        {
            Clients =
            [
                new ClientImportRow(2, "Abebe Printing", "company", "0911223344", null, null, null, null, null, null, null, null),
                new ClientImportRow(3, "Selam Garment", "individual", "+251912345678", null, null, null, null, null, null, null, null),
                new ClientImportRow(4, "Bad Phone Ltd", "company", "12345", null, null, null, null, null, null, null, null),
            ],
        };
        var handler = new ClientImportHandler(
            TestCurrentUser.For(Role.SecondManager),
            reader,
            clients,
            uow,
            new FakeTimeProvider(FixedNow));

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await handler.HandleAsync(stream, dryRun: true, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.DryRun.ShouldBeTrue();
        result.Value.TotalRows.ShouldBe(3);
        result.Value.ImportedCount.ShouldBe(0);
        result.Value.Errors.ShouldContain(e => e.Row == 4 && e.Field == "phone");
        clients.Clients.ShouldBeEmpty();
        uow.SaveCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Import_DuplicatePhoneInFile_ReportsBothRows()
    {
        var clients = new FakeClientRepository();
        var uow = new FakeUnitOfWork();
        var reader = new StubImportSpreadsheetReader
        {
            Clients =
            [
                new ClientImportRow(2, "Client A", "company", "0911223344", null, null, null, null, null, null, null, null),
                new ClientImportRow(5, "Client B", "individual", "0922334455", null, null, null, null, null, null, null, null),
                new ClientImportRow(7, "Client C", "company", "+251911223344", null, null, null, null, null, null, null, null),
            ],
        };
        var handler = new ClientImportHandler(
            TestCurrentUser.For(Role.SecondManager),
            reader,
            clients,
            uow,
            new FakeTimeProvider(FixedNow));

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await handler.HandleAsync(stream, dryRun: false, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ImportedCount.ShouldBe(0);
        result.Value.Errors.ShouldContain(e => e.Row == 2 && e.Field == "phone");
        result.Value.Errors.ShouldContain(e => e.Row == 7 && e.Field == "phone");
        clients.Clients.ShouldBeEmpty();
        uow.SaveCalls.ShouldBe(0);
    }

    [Theory]
    [InlineData(Role.FirstManager)]
    [InlineData(Role.Accountant)]
    [InlineData(Role.Designer)]
    public async Task Import_NonSecondManager_ReturnsForbidden(Role role)
    {
        var clients = new FakeClientRepository();
        var uow = new FakeUnitOfWork();
        var reader = new StubImportSpreadsheetReader();
        var handler = new ClientImportHandler(
            TestCurrentUser.For(role),
            reader,
            clients,
            uow,
            new FakeTimeProvider(FixedNow));

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await handler.HandleAsync(stream, dryRun: true, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }
}

internal sealed class StubImportSpreadsheetReader : IImportSpreadsheetReader
{
    public IReadOnlyList<ClientImportRow> Clients { get; init; } = [];

    public IReadOnlyList<OpeningStockImportRow> OpeningStock { get; init; } = [];

    public Task<Taza.Domain.Common.Result<IReadOnlyList<ClientImportRow>>> ReadClientsAsync(
        Stream stream,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Taza.Domain.Common.Result.Success(Clients));

    public Task<Taza.Domain.Common.Result<IReadOnlyList<OpeningStockImportRow>>> ReadOpeningStockAsync(
        Stream stream,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Taza.Domain.Common.Result.Success(OpeningStock));
}
