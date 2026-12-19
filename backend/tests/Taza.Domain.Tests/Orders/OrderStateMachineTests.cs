using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed partial class OrderStateMachineTests
{
    private static readonly Guid ClientId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid FirstManagerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SecondManagerId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ActionAt = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 5);

    private static Order CreatePendingOrder() =>
        Order.Create(
            "TZ-2026-00030",
            ClientId,
            "State Machine Order",
            null,
            Deadline,
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 100m, "sheet", 10m)],
            FirstManagerId,
            CreatedAt).Value;

    [Fact]
    [Trait("Phase", "P03")]
    public void Hold_FromPendingReview_StoresPreviousStatus()
    {
        // UT-03-11
        var order = CreatePendingOrder();

        var result = order.Apply(
            "hold",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt, "Client travelling"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.OnHold);
        order.PreviousStatus.ShouldBe(OrderStatus.PendingReview);
        order.RowVersion.ShouldBe(2);
        order.History.Count.ShouldBe(2);
        order.History[1].FromStatus.ShouldBe(OrderStatus.PendingReview);
        order.History[1].ToStatus.ShouldBe(OrderStatus.OnHold);
        order.History[1].Action.ShouldBe("hold");
        order.History[1].Note.ShouldBe("Client travelling");
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void Hold_WithoutReason_ReturnsReasonRequired()
    {
        // UT-03-12
        var order = CreatePendingOrder();

        var result = order.Apply(
            "hold",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt, "   "));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_REASON_REQUIRED");
        order.Status.ShouldBe(OrderStatus.PendingReview);
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void Resume_FromOnHold_ReturnsToPreviousStatus()
    {
        // UT-03-13
        var order = CreatePendingOrder();
        order.Apply(
            "hold",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt, "Client travelling"))
            .IsSuccess.ShouldBeTrue();

        var result = order.Apply(
            "resume",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt.AddHours(1)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.PendingReview);
        order.PreviousStatus.ShouldBeNull();
        order.RowVersion.ShouldBe(3);
        order.History.Count.ShouldBe(3);
        order.History[2].FromStatus.ShouldBe(OrderStatus.OnHold);
        order.History[2].ToStatus.ShouldBe(OrderStatus.PendingReview);
        order.History[2].Action.ShouldBe("resume");
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void Resume_WhenNotOnHold_ReturnsInvalidTransition()
    {
        // UT-03-14
        var order = CreatePendingOrder();

        var result = order.Apply(
            "resume",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void Cancel_BySecondManager_MovesToCancelled()
    {
        // UT-03-15
        var order = CreatePendingOrder();
        var heldOrder = CreatePendingOrder();
        heldOrder.Apply(
            "hold",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt, "Paused"))
            .IsSuccess.ShouldBeTrue();

        var cancelPending = order.Apply(
            "cancel",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, "Client cancelled"));
        var cancelHeld = heldOrder.Apply(
            "cancel",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(5), "Cancelled on hold"));

        cancelPending.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Cancelled);
        order.PreviousStatus.ShouldBeNull();

        cancelHeld.IsSuccess.ShouldBeTrue();
        heldOrder.Status.ShouldBe(OrderStatus.Cancelled);
        heldOrder.PreviousStatus.ShouldBeNull();
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void Cancel_ByFirstManager_ReturnsForbidden()
    {
        // UT-03-16
        var order = CreatePendingOrder();

        var result = order.Apply(
            "cancel",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt, "Attempted cancel"));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("AUTH_FORBIDDEN");
        order.Status.ShouldBe(OrderStatus.PendingReview);
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void AnyAction_OnCancelledOrder_ReturnsInvalidTransition()
    {
        // UT-03-17
        var order = CreatePendingOrder();
        order.Apply(
            "cancel",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, "Client cancelled"))
            .IsSuccess.ShouldBeTrue();

        foreach (var action in new[] { "hold", "resume", "cancel" })
        {
            var result = order.Apply(
                action,
                new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(10), "Reason"));

            result.IsSuccess.ShouldBeFalse();
            result.Error.ShouldNotBeNull();
            result.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        }
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void AllowedActions_ForFirstManagerOnPendingReview_IsHoldOnly()
    {
        // UT-03-18
        var order = CreatePendingOrder();

        var actions = OrderStateMachine.Actions(order, Role.FirstManager);

        actions.AllowedActions.ShouldBe(["hold"]);
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void AllowedActions_ForPrintOperator_IsEmpty()
    {
        // UT-03-19
        var order = CreatePendingOrder();

        var actions = OrderStateMachine.Actions(order, Role.PrintOperator);

        actions.AllowedActions.ShouldBeEmpty();
        actions.BlockedActions.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Phase", "P03")]
    public void Actions_ReturnsAllowedAndBlockedLists()
    {
        // UT-03-27
        var order = CreatePendingOrder();

        var result = OrderStateMachine.Actions(order, Role.FirstManager);

        result.AllowedActions.ShouldBe(["hold"]);
        result.BlockedActions.ShouldBeEmpty();
    }
}
