using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Stock;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Stock;

[Trait("Phase", "P05")]
public sealed class StockPermissionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PrintLead_StockInToStore6F_ReturnsForbidden()
    {
        // UT-05-20
        var item = Item.Create("FABRIC-COTTON", "Cotton Fabric", "ጥጥ ጨርቅ", "Fabric", "meter", 120m).Value;
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        stockRepo.Items.Add(item);

        var printLead = new TestCurrentUser
        {
            Role = Role.PrintLead,
            Floor = FloorRules.PrintingFloor,
            UserName = "printlead",
            Permissions = PermissionMatrix.For(Role.PrintLead),
        };

        var allocator = new MaterialAllocator(new FakeMaterialRepository(new FakeOrderRepository()), stockRepo, notificationRepo);
        var handler = new StockInHandler(
            printLead,
            stockRepo,
            notificationRepo,
            allocator,
            new FakeUnitOfWork(),
            new FakeTimeProvider(Now));

        var result = await handler.HandleAsync(new StockInCommand(
            item.Id,
            Location.Store6F,
            Quantity: 100m,
            UnitCost: 120m,
            SupplierId: null,
            Reference: "INV-001",
            Date: DateOnly.FromDateTime(Now.UtcDateTime)));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }

    [Fact]
    public async Task GarmentLead_StockInToStore6F_Allowed()
    {
        // UT-05-21
        var item = Item.Create("FABRIC-COTTON", "Cotton Fabric", "ጥጥ ጨርቅ", "Fabric", "meter", 120m).Value;
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        stockRepo.Items.Add(item);

        var garmentLead = new TestCurrentUser
        {
            Role = Role.GarmentLead,
            Floor = FloorRules.GarmentFloor,
            UserName = "garmentlead",
            Permissions = PermissionMatrix.For(Role.GarmentLead),
        };

        var allocator = new MaterialAllocator(new FakeMaterialRepository(new FakeOrderRepository()), stockRepo, notificationRepo);
        var handler = new StockInHandler(
            garmentLead,
            stockRepo,
            notificationRepo,
            allocator,
            new FakeUnitOfWork(),
            new FakeTimeProvider(Now));

        var result = await handler.HandleAsync(new StockInCommand(
            item.Id,
            Location.Store6F,
            Quantity: 100m,
            UnitCost: 120m,
            SupplierId: null,
            Reference: "INV-002",
            Date: DateOnly.FromDateTime(Now.UtcDateTime)));

        result.IsSuccess.ShouldBeTrue();
        result.Value.OnHand.ShouldBe(100m);
        result.Value.Available.ShouldBe(100m);
        result.Value.LocationCode.ShouldBe(Location.Store6F);
    }
}
