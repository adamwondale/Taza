using Shouldly;
using Taza.Domain.Inventory;

namespace Taza.Domain.Tests.Inventory;

[Trait("Phase", "P05")]
public sealed class StockAlertTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);

    private static (Item Item, Location Store, ItemLocation Loc) CreateSetup(decimal reorderLevel = 200m)
    {
        var item = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4 80gsm", "Paper", "sheet", 2.5m).Value;
        var store = Location.Create(Location.Store2F, "2nd Floor Store", "2ኛ ፎቅ መጋዘን", 2);
        item.SetReorderLevel(store.Id, reorderLevel).IsSuccess.ShouldBeTrue();
        return (item, store, item.Locations[0]);
    }

    private static StockPostRequest Req(Item item, Location store, StockMovementType type, decimal qty) =>
        new(item.Code, store.Code, type, qty, Now, null, null, null, null, null, null, null);

    [Fact]
    public void Post_CrossingIntoLow_RaisesOneAlert()
    {
        // UT-05-11
        var (item, store, loc) = CreateSetup(reorderLevel: 200m);
        StockLedger.Post(loc, Req(item, store, StockMovementType.StockIn, 250m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc, Req(item, store, StockMovementType.Damage, 60m));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Alert.ShouldNotBeNull();
        result.Value.Alert!.PreviousState.ShouldBe(StockState.Ok);
        result.Value.Alert.NewState.ShouldBe(StockState.Low);
        result.Value.Alert.Available.ShouldBe(190m);
        result.Value.Alert.ReorderLevel.ShouldBe(200m);
    }

    [Fact]
    public void Post_StayingLow_RaisesNoAlert()
    {
        // UT-05-12
        var (item, store, loc) = CreateSetup(reorderLevel: 200m);
        StockLedger.Post(loc, Req(item, store, StockMovementType.StockIn, 190m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc, Req(item, store, StockMovementType.Damage, 10m));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Alert.ShouldBeNull();
    }

    [Fact]
    public void Post_LowToOut_RaisesOutAlert()
    {
        // UT-05-13
        var (item, store, loc) = CreateSetup(reorderLevel: 200m);
        StockLedger.Post(loc, Req(item, store, StockMovementType.StockIn, 5m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc, Req(item, store, StockMovementType.Damage, 5m));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Alert.ShouldNotBeNull();
        result.Value.Alert!.PreviousState.ShouldBe(StockState.Low);
        result.Value.Alert.NewState.ShouldBe(StockState.Out);
        result.Value.Alert.Available.ShouldBe(0m);
    }

    [Fact]
    public void Post_BackAboveReorder_RaisesRecoveredAlert()
    {
        // UT-05-14
        var (item, store, loc) = CreateSetup(reorderLevel: 200m);
        StockLedger.Post(loc, Req(item, store, StockMovementType.StockIn, 100m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc, Req(item, store, StockMovementType.StockIn, 150m));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Alert.ShouldNotBeNull();
        result.Value.Alert!.PreviousState.ShouldBe(StockState.Low);
        result.Value.Alert.NewState.ShouldBe(StockState.Ok);
        result.Value.Alert.Available.ShouldBe(250m);
    }
}
