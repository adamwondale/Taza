using Shouldly;
using Taza.Domain.Inventory;

namespace Taza.Domain.Tests.Inventory;

[Trait("Phase", "P05")]
public sealed class StockCountTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ManagerId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Count_PostsAdjustmentForDifferenceOnly()
    {
        // UT-05-19
        var store = Location.Create(Location.Store2F, "2nd Floor Store", "2ኛ ፎቅ መጋዘን", 2);
        var itemA = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4 80gsm", "Paper", "sheet", 2.5m).Value;
        var itemB = Item.Create("INK-BLACK", "Black Ink", "ጥቁር ቀለም", "Ink", "bottle", 120m).Value;
        itemA.SetReorderLevel(store.Id, 20m).IsSuccess.ShouldBeTrue();
        itemB.SetReorderLevel(store.Id, 10m).IsSuccess.ShouldBeTrue();

        var locA = itemA.Locations[0];
        var locB = itemB.Locations[0];
        StockLedger.Post(locA, new StockPostRequest(itemA.Code, store.Code, StockMovementType.StockIn, 100m, Now)).IsSuccess.ShouldBeTrue();
        StockLedger.Post(locB, new StockPostRequest(itemB.Code, store.Code, StockMovementType.StockIn, 50m, Now)).IsSuccess.ShouldBeTrue();

        var count = StockCount.Create(store.Id, ManagerId, Now.AddMinutes(5));

        var resA = count.AddLine(locA, itemA.Code, store.Code, countedQty: 97m, reason: "Missing 3 sheets");
        var resB = count.AddLine(locB, itemB.Code, store.Code, countedQty: 50m, reason: "Matched");

        resA.IsSuccess.ShouldBeTrue();
        resA.Value.ShouldNotBeNull();
        resA.Value!.Movement.Type.ShouldBe(StockMovementType.Adjustment);
        resA.Value.Movement.Quantity.ShouldBe(-3m);
        locA.OnHand.ShouldBe(97m);

        resB.IsSuccess.ShouldBeTrue();
        resB.Value.ShouldBeNull();
        locB.OnHand.ShouldBe(50m);

        count.Lines.Count.ShouldBe(2);
        count.Lines[0].SystemQty.ShouldBe(100m);
        count.Lines[0].CountedQty.ShouldBe(97m);
        count.Lines[0].Variance.ShouldBe(-3m);
        count.Lines[0].AdjustmentMovementId.ShouldBe(resA.Value.Movement.Id);
        count.Lines[1].SystemQty.ShouldBe(50m);
        count.Lines[1].CountedQty.ShouldBe(50m);
        count.Lines[1].Variance.ShouldBe(0m);
        count.Lines[1].AdjustmentMovementId.ShouldBeNull();
    }
}
