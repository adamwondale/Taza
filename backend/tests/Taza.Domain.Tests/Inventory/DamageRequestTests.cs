using Shouldly;
using Taza.Domain.Inventory;

namespace Taza.Domain.Tests.Inventory;

[Trait("Phase", "P05")]
public sealed class DamageRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid LeadId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ManagerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid PhotoId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static (Item Item, Location Store, ItemLocation Loc) CreateSetupWithStock(decimal onHand = 100m)
    {
        var item = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4 80gsm", "Paper", "sheet", 2.5m).Value;
        var store = Location.Create(Location.Store2F, "2nd Floor Store", "2ኛ ፎቅ መጋዘን", 2);
        item.SetReorderLevel(store.Id, 20m).IsSuccess.ShouldBeTrue();
        var loc = item.Locations[0];
        StockLedger.Post(loc, new StockPostRequest(item.Code, store.Code, StockMovementType.StockIn, onHand, Now)).IsSuccess.ShouldBeTrue();
        return (item, store, loc);
    }

    [Fact]
    public void Approve_PostsDamageMovement()
    {
        // UT-05-15
        var (item, store, loc) = CreateSetupWithStock(100m);
        var request = DamageRequest.Create(item.Id, store.Id, 15m, "Water spill", PhotoId, LeadId, Now).Value;

        var result = request.Approve(loc, item.Code, store.Code, ManagerId, Now.AddMinutes(10), "Confirmed");

        result.IsSuccess.ShouldBeTrue();
        request.Status.ShouldBe(DamageRequestStatus.Approved);
        request.MovementId.ShouldBe(result.Value.Movement.Id);
        request.DecidedBy.ShouldBe(ManagerId);
        request.DecidedAt.ShouldBe(Now.AddMinutes(10));
        request.DecisionNote.ShouldBe("Confirmed");
        result.Value.Movement.Type.ShouldBe(StockMovementType.Damage);
        result.Value.Movement.Quantity.ShouldBe(-15m);
        loc.OnHand.ShouldBe(85m);
    }

    [Fact]
    public void Reject_PostsNothing()
    {
        // UT-05-16
        var (item, store, loc) = CreateSetupWithStock(100m);
        var request = DamageRequest.Create(item.Id, store.Id, 15m, "Creased corner", PhotoId, LeadId, Now).Value;

        var result = request.Reject(ManagerId, Now.AddMinutes(10), "Still usable");

        result.IsSuccess.ShouldBeTrue();
        request.Status.ShouldBe(DamageRequestStatus.Rejected);
        request.MovementId.ShouldBeNull();
        request.DecidedBy.ShouldBe(ManagerId);
        request.DecidedAt.ShouldBe(Now.AddMinutes(10));
        request.DecisionNote.ShouldBe("Still usable");
        loc.OnHand.ShouldBe(100m);
    }

    [Fact]
    public void DecideTwice_ReturnsNotPending()
    {
        // UT-05-17
        var (item, store, loc) = CreateSetupWithStock(100m);
        var approved = DamageRequest.Create(item.Id, store.Id, 10m, "Torn sheets", PhotoId, LeadId, Now).Value;
        approved.Approve(loc, item.Code, store.Code, ManagerId, Now.AddMinutes(5), null).IsSuccess.ShouldBeTrue();

        var secondApprove = approved.Approve(loc, item.Code, store.Code, ManagerId, Now.AddMinutes(10), null);
        var rejectAfterApprove = approved.Reject(ManagerId, Now.AddMinutes(10), "Oops");

        secondApprove.IsSuccess.ShouldBeFalse();
        secondApprove.Error!.Code.ShouldBe("STOCK_DAMAGE_NOT_PENDING");
        rejectAfterApprove.IsSuccess.ShouldBeFalse();
        rejectAfterApprove.Error!.Code.ShouldBe("STOCK_DAMAGE_NOT_PENDING");
        loc.OnHand.ShouldBe(90m);
    }

    [Fact]
    public void Create_WithoutPhoto_Fails()
    {
        // UT-05-18
        var result = DamageRequest.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), 5m, "Damaged", Guid.Empty, LeadId, Now);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }
}
