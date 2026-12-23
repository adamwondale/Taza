using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed class ProductionTicketCloseTests
{
    private static readonly Guid OrderId = Guid.Parse("01950000-0000-7000-8000-000000001001");
    private static readonly Guid OrderLineId = Guid.Parse("01950000-0000-7000-8000-000000001002");
    private static readonly Guid ClientId = Guid.Parse("01950000-0000-7000-8000-000000001003");
    private static readonly Guid FirstManagerId = Guid.Parse("01950000-0000-7000-8000-000000001004");
    private static readonly Guid SecondManagerId = Guid.Parse("01950000-0000-7000-8000-000000001005");
    private static readonly Guid OperatorId = Guid.Parse("01950000-0000-7000-8000-000000001006");
    private static readonly Guid PhotoId = Guid.Parse("01950000-0000-7000-8000-000000001007");
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ActionAt = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 30);

    [Theory]
    [Trait("Phase", "P10")]
    [InlineData(ProductionTicketStatus.Queued)]
    [InlineData(ProductionTicketStatus.InProgress)]
    [InlineData(ProductionTicketStatus.Paused)]
    public void CloseOnCancel_ActiveTicket_TransitionsToClosed(ProductionTicketStatus startStatus)
    {
        var ticket = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 2, targetQty: 100m, CreatedAt).Value;
        if (startStatus == ProductionTicketStatus.InProgress)
        {
            ticket.ChangeStatus(ProductionTicketStatus.InProgress, null, CreatedAt.AddMinutes(5)).IsSuccess.ShouldBeTrue();
        }
        else if (startStatus == ProductionTicketStatus.Paused)
        {
            ticket.ChangeStatus(ProductionTicketStatus.Paused, "Machine jam", CreatedAt.AddMinutes(5)).IsSuccess.ShouldBeTrue();
        }

        var rowVersionBefore = ticket.RowVersion;

        var result = ticket.CloseOnCancel(ActionAt);

        result.IsSuccess.ShouldBeTrue();
        ticket.Status.ShouldBe(ProductionTicketStatus.Closed);
        ticket.PauseReason.ShouldBe("Order cancelled");
        ticket.UpdatedAt.ShouldBe(ActionAt);
        ticket.RowVersion.ShouldBe(rowVersionBefore + 1);
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void CloseOnCancel_WithCustomReason_SetsTrimmedReason()
    {
        var ticket = ProductionTicket.CreateSample(OrderId, OrderLineId, floor: 6, CreatedAt).Value;

        var result = ticket.CloseOnCancel(ActionAt, "  Client withdrew order  ");

        result.IsSuccess.ShouldBeTrue();
        ticket.Status.ShouldBe(ProductionTicketStatus.Closed);
        ticket.PauseReason.ShouldBe("Client withdrew order");
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void CloseOnCancel_FinishedOrClosedTicket_IsNoOp()
    {
        var readyTicket = ProductionTicket.CreateSample(OrderId, OrderLineId, floor: 2, CreatedAt).Value;
        readyTicket.AddPhotos([PhotoId], CreatedAt.AddMinutes(5)).IsSuccess.ShouldBeTrue();
        readyTicket.MarkReady(CreatedAt.AddMinutes(10)).IsSuccess.ShouldBeTrue();
        var readyRowVersion = readyTicket.RowVersion;

        readyTicket.CloseOnCancel(ActionAt).IsSuccess.ShouldBeTrue();
        readyTicket.Status.ShouldBe(ProductionTicketStatus.Ready);
        readyTicket.RowVersion.ShouldBe(readyRowVersion);

        var completedTicket = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 2, targetQty: 10m, CreatedAt).Value;
        completedTicket.MarkComplete(CreatedAt.AddMinutes(10)).IsSuccess.ShouldBeTrue();
        var completedRowVersion = completedTicket.RowVersion;

        completedTicket.CloseOnCancel(ActionAt).IsSuccess.ShouldBeTrue();
        completedTicket.Status.ShouldBe(ProductionTicketStatus.Completed);
        completedTicket.RowVersion.ShouldBe(completedRowVersion);

        var closedTicket = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 2, targetQty: 10m, CreatedAt).Value;
        closedTicket.CloseOnCancel(ActionAt, "First cancel").IsSuccess.ShouldBeTrue();
        var closedRowVersion = closedTicket.RowVersion;

        closedTicket.CloseOnCancel(ActionAt.AddMinutes(5), "Second cancel").IsSuccess.ShouldBeTrue();
        closedTicket.Status.ShouldBe(ProductionTicketStatus.Closed);
        closedTicket.PauseReason.ShouldBe("First cancel");
        closedTicket.RowVersion.ShouldBe(closedRowVersion);
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void MutatingMethods_WhenTicketIsClosed_FailWithInvalidTransition()
    {
        var ticket = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 2, targetQty: 50m, CreatedAt).Value;
        ticket.CloseOnCancel(ActionAt).IsSuccess.ShouldBeTrue();

        var assign = ticket.Assign([OperatorId], ActionAt.AddMinutes(1));
        assign.IsSuccess.ShouldBeFalse();
        assign.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");

        var changeStatus = ticket.ChangeStatus(ProductionTicketStatus.InProgress, null, ActionAt.AddMinutes(1));
        changeStatus.IsSuccess.ShouldBeFalse();
        changeStatus.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");

        var addPhotos = ticket.AddPhotos([PhotoId], ActionAt.AddMinutes(1));
        addPhotos.IsSuccess.ShouldBeFalse();
        addPhotos.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");

        var markReady = ticket.MarkReady(ActionAt.AddMinutes(1));
        markReady.IsSuccess.ShouldBeFalse();
        markReady.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");

        var markComplete = ticket.MarkComplete(ActionAt.AddMinutes(1));
        markComplete.IsSuccess.ShouldBeFalse();
        markComplete.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void Order_IsLocked_TrueOnlyForTerminalStatuses()
    {
        var lines = new[] { new OrderLineInput(OrderLineKind.Print, "Flyer", 100m, "pcs", 2m) };
        var order = Order.Create(
            "TZ-2026-00999",
            ClientId,
            "Lock Test",
            null,
            Deadline,
            PaymentTerms.Credit,
            lines,
            FirstManagerId,
            CreatedAt,
            sampleRequired: false).Value;

        order.IsLocked.ShouldBeFalse();

        order.Apply("cancel", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, Reason: "Cancelled"))
            .IsSuccess.ShouldBeTrue();
        order.IsLocked.ShouldBeTrue();

        var deliveredOrder = Order.Create(
            "TZ-2026-00998",
            ClientId,
            "Delivered Test",
            null,
            Deadline,
            PaymentTerms.Credit,
            lines,
            FirstManagerId,
            CreatedAt,
            sampleRequired: false).Value;

        deliveredOrder.Apply("start-design", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, DesignerId: OperatorId)).IsSuccess.ShouldBeTrue();
        deliveredOrder.IsLocked.ShouldBeFalse();
        deliveredOrder.Apply("upload-proof", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(1), FileIds: [PhotoId])).IsSuccess.ShouldBeTrue();
        deliveredOrder.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt.AddMinutes(2), ShareChannel: ShareChannel.Telegram)).IsSuccess.ShouldBeTrue();
        deliveredOrder.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt.AddMinutes(3), Decision: ClientDecision.Approved)).IsSuccess.ShouldBeTrue();
        deliveredOrder.Apply("skip-sample", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(4), Reason: "Skip")).IsSuccess.ShouldBeTrue();
        deliveredOrder.SetMaterialStatus(MaterialStatus.Ready);
        deliveredOrder.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(5))).IsSuccess.ShouldBeTrue();
        deliveredOrder.Apply("report-production-complete", new OrderActionContext(Role.PrintLead, OperatorId, ActionAt.AddMinutes(6), TicketFloor: 2, TicketGoodQty: 100m, TicketTargetQty: 100m, AllMassTicketsCompleted: true)).IsSuccess.ShouldBeTrue();
        deliveredOrder.SetPaymentStatus(PaymentStatus.Paid);
        deliveredOrder.Apply("auto-ready-for-delivery", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(7))).IsSuccess.ShouldBeTrue();
        deliveredOrder.IsLocked.ShouldBeFalse();
        deliveredOrder.Apply("close-order", new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(8), Reason: "Done")).IsSuccess.ShouldBeTrue();
        deliveredOrder.IsLocked.ShouldBeTrue();
    }
}
