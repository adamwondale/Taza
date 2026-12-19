using Shouldly;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P04")]
public sealed class DesignQueueQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DesignQueueItemDto_HasZeroMonetaryFields()
    {
        var propertyNames = typeof(DesignQueueItemDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        propertyNames.ShouldNotContain("Subtotal");
        propertyNames.ShouldNotContain("Discount");
        propertyNames.ShouldNotContain("TotalAmount");
        propertyNames.ShouldNotContain("UnitPrice");
        propertyNames.ShouldNotContain("LineTotal");
    }

    [Fact]
    public async Task Unassigned_ReturnsOnlyDesignInProgressWithoutDesigner_SortedByDeadline()
    {
        // UT-04-21
        var clientId = Guid.CreateVersion7();
        var smId = Guid.CreateVersion7();
        var designerId = Guid.CreateVersion7();

        var assignedOrder = new OrderBuilder()
            .WithOrderNo("TZ-2026-00001")
            .WithClientId(clientId)
            .WithTitle("Assigned Order")
            .WithDeadline(new DateOnly(2026, 12, 5))
            .Build();
        assignedOrder.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, Now, DesignerId: designerId)).IsSuccess.ShouldBeTrue();

        var laterUnassigned = new OrderBuilder()
            .WithOrderNo("TZ-2026-00002")
            .WithClientId(clientId)
            .WithTitle("Later Unassigned")
            .WithDeadline(new DateOnly(2026, 12, 20))
            .Build();
        laterUnassigned.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, Now)).IsSuccess.ShouldBeTrue();

        var earlierUnassigned = new OrderBuilder()
            .WithOrderNo("TZ-2026-00003")
            .WithClientId(clientId)
            .WithTitle("Earlier Unassigned")
            .WithDeadline(new DateOnly(2026, 12, 10))
            .Build();
        earlierUnassigned.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, Now)).IsSuccess.ShouldBeTrue();

        var orders = new FakeOrderRepository();
        orders.ClientNames[clientId] = "Acme Client";
        orders.UserNames[designerId] = "Abebe Designer";
        orders.Orders.AddRange([assignedOrder, laterUnassigned, earlierUnassigned]);

        var handler = new ListDesignQueueHandler(TestCurrentUser.For(Role.Designer), orders);
        var result = await handler.HandleAsync(new ListDesignQueueQuery("unassigned"));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Select(x => x.OrderNo).ShouldBe(["TZ-2026-00003", "TZ-2026-00002"]);
        result.Value.All(x => x.AssignedDesignerId is null).ShouldBeTrue();
    }

    [Fact]
    public async Task Mine_ReturnsOnlyAssignedToCurrentUser_AndExcludesNonDesignOrders()
    {
        var clientId = Guid.CreateVersion7();
        var smId = Guid.CreateVersion7();
        var currentUser = TestCurrentUser.For(Role.Designer);
        var myId = currentUser.UserId!.Value;
        var otherDesignerId = Guid.CreateVersion7();

        var myOrder = new OrderBuilder()
            .WithOrderNo("TZ-2026-00010")
            .WithClientId(clientId)
            .WithDeadline(new DateOnly(2026, 12, 12))
            .Build();
        myOrder.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, Now, DesignerId: myId)).IsSuccess.ShouldBeTrue();

        var otherOrder = new OrderBuilder()
            .WithOrderNo("TZ-2026-00011")
            .WithClientId(clientId)
            .WithDeadline(new DateOnly(2026, 12, 8))
            .Build();
        otherOrder.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, Now, DesignerId: otherDesignerId)).IsSuccess.ShouldBeTrue();

        var pendingOrder = new OrderBuilder()
            .WithOrderNo("TZ-2026-00012")
            .WithClientId(clientId)
            .WithDeadline(new DateOnly(2026, 12, 6))
            .Build();

        var orders = new FakeOrderRepository();
        orders.ClientNames[clientId] = "Acme Client";
        orders.UserNames[myId] = "Designer One";
        orders.UserNames[otherDesignerId] = "Designer Two";
        orders.Orders.AddRange([myOrder, otherOrder, pendingOrder]);

        var handler = new ListDesignQueueHandler(currentUser, orders);
        var result = await handler.HandleAsync(new ListDesignQueueQuery("me"));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Select(x => x.OrderNo).ShouldBe(["TZ-2026-00010"]);
    }
}
