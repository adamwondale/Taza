using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Import;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Import;

[Trait("Phase", "P13")]
public sealed class OpeningStockImportTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Import_PostsStockInWithOpeningReference()
    {
        var stock = new FakeStockRepository();
        var item1 = Item.Create("VIN-01", "Vinyl 1m", "ቪኒል", "Media", "m", 120m).Value;
        var item2 = Item.Create("BAN-01", "Banner 1m", "ባነር", "Media", "m", 95m).Value;
        var item3 = Item.Create("TSH-01", "T-Shirt M", "ቲሸርት", "Garment", "pcs", 250m).Value;
        stock.Items.AddRange([item1, item2, item3]);
        var uow = new FakeUnitOfWork();
        var reader = new StubImportSpreadsheetReader
        {
            OpeningStock =
            [
                new OpeningStockImportRow(2, "VIN-01", Location.Store2F, 50m, 120m),
                new OpeningStockImportRow(3, "BAN-01", Location.Store2F, 30m, 95m),
                new OpeningStockImportRow(4, "TSH-01", Location.Store6F, 100m, 250m),
            ],
        };
        var handler = new OpeningStockImportHandler(
            TestCurrentUser.For(Role.SecondManager),
            reader,
            stock,
            uow,
            new FakeTimeProvider(FixedNow));

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await handler.HandleAsync(stream, dryRun: false, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.DryRun.ShouldBeFalse();
        result.Value.TotalRows.ShouldBe(3);
        result.Value.ImportedCount.ShouldBe(3);
        result.Value.Errors.ShouldBeEmpty();
        stock.Movements.Count.ShouldBe(3);
        stock.Movements.ShouldAllBe(m => m.Type == StockMovementType.StockIn);
        stock.Movements.ShouldAllBe(m => m.Reference == "OPENING");
        stock.Movements.ShouldAllBe(m => m.At == FixedNow);
        uow.SaveCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Import_UnknownItemCode_Fails()
    {
        var stock = new FakeStockRepository();
        var uow = new FakeUnitOfWork();
        var reader = new StubImportSpreadsheetReader
        {
            OpeningStock =
            [
                new OpeningStockImportRow(2, "UNKNOWN-99", Location.Store2F, 10m, 50m),
            ],
        };
        var handler = new OpeningStockImportHandler(
            TestCurrentUser.For(Role.SecondManager),
            reader,
            stock,
            uow,
            new FakeTimeProvider(FixedNow));

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await handler.HandleAsync(stream, dryRun: false, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ImportedCount.ShouldBe(0);
        result.Value.Errors.ShouldContain(e => e.Row == 2 && e.Field == "itemCode");
        stock.Movements.ShouldBeEmpty();
        uow.SaveCalls.ShouldBe(0);
    }

    [Theory]
    [InlineData(Role.FirstManager)]
    [InlineData(Role.Accountant)]
    [InlineData(Role.PrintLead)]
    public async Task Import_NonSecondManager_ReturnsForbidden(Role role)
    {
        var stock = new FakeStockRepository();
        var uow = new FakeUnitOfWork();
        var reader = new StubImportSpreadsheetReader();
        var handler = new OpeningStockImportHandler(
            TestCurrentUser.For(role),
            reader,
            stock,
            uow,
            new FakeTimeProvider(FixedNow));

        await using var stream = new MemoryStream([1, 2, 3]);
        var result = await handler.HandleAsync(stream, dryRun: true, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }
}
