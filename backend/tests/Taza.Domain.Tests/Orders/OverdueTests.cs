using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P03")]
public sealed class OverdueTests
{
    private static readonly Guid ClientId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ActorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 20, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IsOverdue_DeadlinePassedAndOpen_True()
    {
        // UT-03-23
        var deadline = new DateOnly(2026, 11, 27);
        var today = new DateOnly(2026, 11, 28);
        var order = Order.Create(
            "TZ-2026-00020",
            ClientId,
            "Overdue order",
            null,
            deadline,
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 1m, "pcs", 500m)],
            ActorId,
            CreatedAt).Value;

        order.IsOverdue(today).ShouldBeTrue();
    }

    [Fact]
    public void IsOverdue_Cancelled_False()
    {
        // UT-03-24
        var deadline = new DateOnly(2026, 11, 27);
        var today = new DateOnly(2026, 11, 28);
        var order = Order.Create(
            "TZ-2026-00021",
            ClientId,
            "Cancelled order",
            null,
            deadline,
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 1m, "pcs", 500m)],
            ActorId,
            CreatedAt).Value;

        order.Apply(
            "cancel",
            new OrderActionContext(Role.SecondManager, ActorId, CreatedAt.AddHours(1), "Cancelled"))
            .IsSuccess.ShouldBeTrue();

        order.IsOverdue(today).ShouldBeFalse();
        Order.IsOverdue(deadline, OrderStatus.DeliveredAndClosed, today).ShouldBeFalse();
    }
}
