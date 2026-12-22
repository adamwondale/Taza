using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed partial class OrderStateMachineTests
{
    private static Order CreateSampleApprovedOrder(
        MaterialStatus materialStatus = MaterialStatus.Ready,
        PaymentTerms paymentTerms = PaymentTerms.Credit,
        DepositGate? depositGate = null,
        int? depositPercent = null,
        IReadOnlyList<OrderLineInput>? lines = null)
    {
        var orderLines = lines ?? [new OrderLineInput(OrderLineKind.Print, "Flyer", 500m, "pcs", 2m)];
        var order = Order.Create(
            "TZ-2026-00080",
            ClientId,
            "Mass Production Order",
            null,
            Deadline,
            paymentTerms,
            orderLines,
            FirstManagerId,
            CreatedAt,
            sampleRequired: false,
            depositPercent: depositPercent,
            depositGate: depositGate).Value;

        order.Apply(
            "start-design",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, DesignerId: Designer1Id))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer1Id, ActionAt.AddMinutes(10), FileIds: [ProofFileId]))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "mark-proof-shared",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(20),
                ShareChannel: ShareChannel.Telegram))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(30),
                Decision: ClientDecision.Approved,
                ClientContact: "Ato Abebe"))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "skip-sample",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(35),
                Reason: "Repeat order"))
            .IsSuccess.ShouldBeTrue();

        order.SetMaterialStatus(materialStatus);
        return order;
    }

    private static Order CreateMassProductionActiveOrder(
        IReadOnlyList<OrderLineInput>? lines = null,
        MaterialStatus materialStatus = MaterialStatus.Ready)
    {
        var order = CreateSampleApprovedOrder(materialStatus: materialStatus, lines: lines);
        order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40),
                DepositSatisfied: true))
            .IsSuccess.ShouldBeTrue();
        return order;
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_MaterialsReady_MovesToMassProductionActive()
    {
        // UT-08-01
        var order = CreateSampleApprovedOrder(materialStatus: MaterialStatus.Ready);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.MassProductionActive);
        var authEvent = result.Value.OfType<MassProductionAuthorizedEvent>().ShouldHaveSingleItem();
        authEvent.OrderId.ShouldBe(order.Id);
        authEvent.UserId.ShouldBe(SecondManagerId);
        authEvent.At.ShouldBe(ActionAt.AddMinutes(40));
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_MaterialsShortage_ReturnsMaterialsNotReady()
    {
        // UT-08-02
        var order = CreateSampleApprovedOrder(materialStatus: MaterialStatus.Shortage);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40)));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_MATERIALS_NOT_READY");
        order.Status.ShouldBe(OrderStatus.SampleApproved);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_MaterialsNotDefined_ReturnsMaterialsNotReady()
    {
        // UT-08-03
        var order = CreateSampleApprovedOrder(materialStatus: MaterialStatus.NotDefined);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40)));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_MATERIALS_NOT_READY");
        order.Status.ShouldBe(OrderStatus.SampleApproved);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_External_Allowed()
    {
        // UT-08-04
        var order = CreateSampleApprovedOrder(materialStatus: MaterialStatus.External);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.MassProductionActive);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_DepositBeforeProductionNotPaid_ReturnsDepositNotReceived()
    {
        // UT-08-05
        var order = CreateSampleApprovedOrder(
            materialStatus: MaterialStatus.Ready,
            paymentTerms: PaymentTerms.Deposit,
            depositGate: DepositGate.BeforeProduction,
            depositPercent: 50);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40),
                DepositSatisfied: false));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_DEPOSIT_NOT_RECEIVED");
        order.Status.ShouldBe(OrderStatus.SampleApproved);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_ByFirstManager_ReturnsForbidden()
    {
        // UT-08-06
        var order = CreateSampleApprovedOrder(materialStatus: MaterialStatus.Ready);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(40)));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("AUTH_FORBIDDEN");
        order.Status.ShouldBe(OrderStatus.SampleApproved);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Complete_GoodReachesTarget_ByLead_MovesToProductionCompleted()
    {
        // UT-08-12
        var order = CreateMassProductionActiveOrder();

        var result = order.Apply(
            "report-production-complete",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddHours(2),
                TicketFloor: 2,
                TicketGoodQty: 500m,
                TicketTargetQty: 500m,
                AllMassTicketsCompleted: true));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
        var completedEvent = result.Value.OfType<ProductionCompletedEvent>().ShouldHaveSingleItem();
        completedEvent.OrderId.ShouldBe(order.Id);
        completedEvent.UserId.ShouldBe(PrintLeadId);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Complete_BelowTarget_ByLead_ReturnsTargetNotReached()
    {
        // UT-08-13
        var order = CreateMassProductionActiveOrder();

        var result = order.Apply(
            "report-production-complete",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddHours(2),
                TicketFloor: 2,
                TicketGoodQty: 480m,
                TicketTargetQty: 500m,
                AllMassTicketsCompleted: true));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_TARGET_NOT_REACHED");
        order.Status.ShouldBe(OrderStatus.MassProductionActive);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Complete_BelowTarget_BySecondManagerWithReason_Allowed()
    {
        // UT-08-14
        var order = CreateMassProductionActiveOrder();

        var result = order.Apply(
            "report-production-complete",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddHours(2),
                Reason: "20 spoiled, client agreed",
                TicketFloor: 2,
                TicketGoodQty: 480m,
                TicketTargetQty: 500m,
                AllMassTicketsCompleted: true));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
        order.History[^1].Note.ShouldBe("20 spoiled, client agreed");
        result.Value.OfType<ProductionCompletedEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Authorize_MixedOrder_CreatesMassTicketPerLine()
    {
        // UT-08-19
        var order = CreateSampleApprovedOrder(
            materialStatus: MaterialStatus.Ready,
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["S"] = 40m, ["M"] = 60m }),
                new OrderLineInput(OrderLineKind.Service, "Delivery", 1m, "job", 200m),
            ]);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(40)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.MassProductionActive);
        result.Value.OfType<MassProductionAuthorizedEvent>().ShouldHaveSingleItem();
        var ticketEvents = result.Value.OfType<MassTicketCreatedEvent>().ToList();
        ticketEvents.Count.ShouldBe(2);
        ticketEvents.ShouldContain(e =>
            e.OrderId == order.Id
            && e.OrderLineId == order.Lines[0].Id
            && e.Floor == 2
            && e.TargetQty == 2m);
        ticketEvents.ShouldContain(e =>
            e.OrderId == order.Id
            && e.OrderLineId == order.Lines[1].Id
            && e.Floor == 6
            && e.TargetQty == 100m);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void CompleteFirstOfTwoTickets_OrderStaysMassProductionActive()
    {
        // UT-08-20
        var order = CreateMassProductionActiveOrder(
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["S"] = 40m, ["M"] = 60m }),
            ]);

        var result = order.Apply(
            "report-production-complete",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddHours(2),
                TicketFloor: 2,
                TicketGoodQty: 2m,
                TicketTargetQty: 2m,
                AllMassTicketsCompleted: false));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.MassProductionActive);
        result.Value.OfType<ProductionCompletedEvent>().ShouldBeEmpty();
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void CompleteLastTicket_MovesOrderToProductionCompleted()
    {
        // UT-08-21
        var order = CreateMassProductionActiveOrder(
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["S"] = 40m, ["M"] = 60m }),
            ]);

        var result = order.Apply(
            "report-production-complete",
            new OrderActionContext(
                Role.GarmentLead,
                GarmentLeadId,
                ActionAt.AddHours(3),
                TicketFloor: 6,
                TicketGoodQty: 100m,
                TicketTargetQty: 100m,
                AllMassTicketsCompleted: true));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
        var completedEvent = result.Value.OfType<ProductionCompletedEvent>().ShouldHaveSingleItem();
        completedEvent.OrderId.ShouldBe(order.Id);
        completedEvent.UserId.ShouldBe(GarmentLeadId);
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void Actions_MaterialsShortage_ReportsAuthorizeBlocked()
    {
        // UT-08-22
        var order = CreateSampleApprovedOrder(materialStatus: MaterialStatus.Shortage);

        var actions = OrderStateMachine.Actions(order, Role.SecondManager);

        actions.AllowedActions.ShouldNotContain("authorize-mass-production");
        actions.BlockedActions.ShouldContain(b =>
            b.Action == "authorize-mass-production" && b.Code == "ORDER_MATERIALS_NOT_READY");
    }
}
