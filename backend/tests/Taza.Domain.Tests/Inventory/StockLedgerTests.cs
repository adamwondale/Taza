using Shouldly;
using Taza.Domain.Inventory;

namespace Taza.Domain.Tests.Inventory;

[Trait("Phase", "P05")]
public sealed class StockLedgerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static (Item Item, Location Store2F, Location Store6F, ItemLocation Loc2F, ItemLocation Loc6F) CreateSetup(decimal reorder2F = 200m, decimal reorder6F = 50m)
    {
        var item = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4 80gsm", "Paper", "sheet", 2.5m).Value;
        var store2F = Location.Create(Location.Store2F, "2nd Floor Store", "2ኛ ፎቅ መጋዘን", 2);
        var store6F = Location.Create(Location.Store6F, "6th Floor Store", "6ኛ ፎቅ መጋዘን", 6);
        item.SetReorderLevel(store2F.Id, reorder2F).IsSuccess.ShouldBeTrue();
        item.SetReorderLevel(store6F.Id, reorder6F).IsSuccess.ShouldBeTrue();
        return (item, store2F, store6F, item.Locations[0], item.Locations[1]);
    }

    private static StockPostRequest Req(
        Item item,
        Location location,
        StockMovementType type,
        decimal quantity,
        string? reference = "REF-1",
        string? reason = null) =>
        new(
            ItemCode: item.Code,
            LocationCode: location.Code,
            Type: type,
            Quantity: quantity,
            At: Now,
            UnitCost: null,
            OrderId: null,
            Reference: reference,
            Reason: reason,
            SupplierId: null,
            ApprovedBy: UserId,
            MovementDate: DateOnly.FromDateTime(Now.UtcDateTime));

    [Fact]
    public void StockIn_IncreasesOnHand()
    {
        // UT-05-01
        var (item, store2F, _, loc2F, _) = CreateSetup();

        var result = StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 1200m));

        result.IsSuccess.ShouldBeTrue();
        loc2F.OnHand.ShouldBe(1200m);
        loc2F.Available.ShouldBe(1200m);
        result.Value.Movement.Type.ShouldBe(StockMovementType.StockIn);
        result.Value.Movement.Quantity.ShouldBe(1200m);
    }

    [Fact]
    public void Damage_DecreasesOnHand()
    {
        // UT-05-02
        var (item, store2F, _, loc2F, _) = CreateSetup();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 1200m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.Damage, 20m, reason: "Water damage"));

        result.IsSuccess.ShouldBeTrue();
        loc2F.OnHand.ShouldBe(1180m);
        loc2F.Available.ShouldBe(1180m);
        result.Value.Movement.Type.ShouldBe(StockMovementType.Damage);
        result.Value.Movement.Quantity.ShouldBe(-20m);
    }

    [Fact]
    public void Damage_MoreThanOnHand_ReturnsNegativeNotAllowed()
    {
        // UT-05-03
        var (item, store2F, _, loc2F, _) = CreateSetup();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 10m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.Damage, 11m, reason: "Spoiled"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("STOCK_NEGATIVE_NOT_ALLOWED");
        loc2F.OnHand.ShouldBe(10m);
    }

    [Fact]
    public void Adjustment_Negative_BelowZero_Fails()
    {
        // UT-05-04
        var (item, store2F, _, loc2F, _) = CreateSetup();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 10m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.Adjustment, -11m, reason: "Count variance"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("STOCK_NEGATIVE_NOT_ALLOWED");
        loc2F.OnHand.ShouldBe(10m);
    }

    [Fact]
    public void TransferOut_ThenIn_MovesQuantityBetweenStores()
    {
        // UT-05-05
        var (item, store2F, store6F, loc2F, loc6F) = CreateSetup();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 100m)).IsSuccess.ShouldBeTrue();

        var outResult = StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.TransferOut, 30m, reference: "TR-1"));
        outResult.IsSuccess.ShouldBeTrue();
        loc2F.OnHand.ShouldBe(70m);
        loc6F.OnHand.ShouldBe(0m);

        var inResult = StockLedger.Post(loc6F, Req(item, store6F, StockMovementType.TransferIn, 30m, reference: "TR-1"));
        inResult.IsSuccess.ShouldBeTrue();
        loc6F.OnHand.ShouldBe(30m);
        outResult.Value.Movement.Quantity.ShouldBe(-30m);
        inResult.Value.Movement.Quantity.ShouldBe(30m);
    }

    [Fact]
    public void TransferOut_ExceedingAvailable_Fails()
    {
        // UT-05-06
        var (item, store2F, _, loc2F, _) = CreateSetup();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 100m)).IsSuccess.ShouldBeTrue();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.Reserve, 80m)).IsSuccess.ShouldBeTrue();

        var result = StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.TransferOut, 30m));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("STOCK_INSUFFICIENT");
        loc2F.OnHand.ShouldBe(100m);
        loc2F.Reserved.ShouldBe(80m);
    }

    [Fact]
    public void Available_IsOnHandMinusReserved()
    {
        // UT-05-07
        var (item, store2F, _, loc2F, _) = CreateSetup();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.StockIn, 100m)).IsSuccess.ShouldBeTrue();
        StockLedger.Post(loc2F, Req(item, store2F, StockMovementType.Reserve, 40m)).IsSuccess.ShouldBeTrue();

        loc2F.OnHand.ShouldBe(100m);
        loc2F.Reserved.ShouldBe(40m);
        loc2F.Available.ShouldBe(60m);
    }
}
