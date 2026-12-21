using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Materials;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Materials;

[Trait("Phase", "P06")]
public sealed class MaterialEditTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task EditLines_AfterMassProductionAuthorized_ReturnsLocked()
    {
        // UT-06-14
        var sm = new TestCurrentUser
        {
            Role = Role.SecondManager,
            Floor = FloorRules.DefaultFloorFor(Role.SecondManager),
            UserName = "sm",
            Permissions = PermissionMatrix.For(Role.SecondManager),
        };

        var orderRepo = new FakeOrderRepository();
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);

        var order = Order.Create(
            "TZ-2026-00001",
            Guid.CreateVersion7(),
            "Locked Order",
            new OrderSpecifications(),
            Today.AddDays(7),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Flyer", 100m, "sheet", 10m)],
            sm.UserId!.Value,
            Now).Value;
        typeof(Order).GetProperty(nameof(Order.Status))!.SetValue(order, OrderStatus.MassProductionActive);
        orderRepo.Orders.Add(order);

        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);
        var handler = new ReplaceOrderMaterialsHandler(
            sm,
            orderRepo,
            stockRepo,
            allocator,
            new FakeUnitOfWork(),
            new FakeTimeProvider(Now));

        var result = await handler.HandleAsync(new ReplaceOrderMaterialsCommand(order.Id, []));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("ORDER_LOCKED");
    }

    [Fact]
    public async Task EditLines_ByFirstManager_ReturnsForbidden()
    {
        // UT-06-15
        var fm = new TestCurrentUser
        {
            Role = Role.FirstManager,
            Floor = FloorRules.DefaultFloorFor(Role.FirstManager),
            UserName = "fm",
            Permissions = PermissionMatrix.For(Role.FirstManager),
        };

        var orderRepo = new FakeOrderRepository();
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var handler = new ReplaceOrderMaterialsHandler(
            fm,
            orderRepo,
            stockRepo,
            allocator,
            new FakeUnitOfWork(),
            new FakeTimeProvider(Now));

        var result = await handler.HandleAsync(new ReplaceOrderMaterialsCommand(Guid.CreateVersion7(), []));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }
}
