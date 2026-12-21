using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed partial class OrderStateMachineTests
{
    private static readonly Guid PrintLeadId = Guid.Parse("66666666-6666-6666-6666-666666666661");
    private static readonly Guid PrintOperatorId = Guid.Parse("66666666-6666-6666-6666-666666666662");
    private static readonly Guid GarmentLeadId = Guid.Parse("66666666-6666-6666-6666-666666666663");
    private static readonly Guid GarmentOperatorId = Guid.Parse("66666666-6666-6666-6666-666666666664");

    private static Order CreateDesignApprovedOrder(
        IReadOnlyList<OrderLineInput>? lines = null,
        bool sampleRequired = true)
    {
        var orderLines = lines ?? [new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m)];
        var order = Order.Create(
            "TZ-2026-00070",
            ClientId,
            "Sample Gate Order",
            null,
            Deadline,
            PaymentTerms.Credit,
            orderLines,
            FirstManagerId,
            CreatedAt,
            sampleRequired: sampleRequired).Value;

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

        return order;
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void DesignApproved_SampleRequired_AutoStartsSampleOnFloor2ForPrinting()
    {
        // UT-07-01
        var order = CreateDesignApprovedOrder(
            [new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m)],
            sampleRequired: true);

        var result = order.Apply(
            "auto-start-sample",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(31)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
        var ticketEvent = result.Value.OfType<SampleTicketCreatedEvent>().ShouldHaveSingleItem();
        ticketEvent.OrderId.ShouldBe(order.Id);
        ticketEvent.OrderLineId.ShouldBe(order.Lines[0].Id);
        ticketEvent.Floor.ShouldBe(2);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void DesignApproved_Garment_TicketOnFloor6()
    {
        // UT-07-02
        var order = CreateDesignApprovedOrder(
            [new OrderLineInput(
                OrderLineKind.Garment,
                "T-shirt",
                100m,
                "pcs",
                50m,
                SizeBreakdown: new Dictionary<string, decimal> { ["M"] = 60m, ["L"] = 40m })],
            sampleRequired: true);

        var result = order.Apply(
            "auto-start-sample",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(31)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
        var ticketEvent = result.Value.OfType<SampleTicketCreatedEvent>().ShouldHaveSingleItem();
        ticketEvent.OrderId.ShouldBe(order.Id);
        ticketEvent.OrderLineId.ShouldBe(order.Lines[0].Id);
        ticketEvent.Floor.ShouldBe(6);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void SkipSample_SampleNotRequired_BySecondManager_MovesToSampleApproved()
    {
        // UT-07-03
        var order = CreateDesignApprovedOrder(sampleRequired: false);

        var result = order.Apply(
            "skip-sample",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(35),
                Reason: "Repeat order"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleApproved);
        var waivedEvent = result.Value.OfType<SampleWaivedEvent>().ShouldHaveSingleItem();
        waivedEvent.OrderId.ShouldBe(order.Id);
        waivedEvent.Reason.ShouldBe("Repeat order");
        order.History[^1].Note.ShouldBe("Sample waived: Repeat order");
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void SkipSample_WhenSampleRequired_ReturnsInvalidTransition()
    {
        // UT-07-04
        var order = CreateDesignApprovedOrder(sampleRequired: true);

        var result = order.Apply(
            "skip-sample",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(35),
                Reason: "Repeat order"));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        order.Status.ShouldBe(OrderStatus.DesignApproved);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void DesignApproved_MixedOrder_CreatesTicketPerLineOnEachFloor()
    {
        // UT-07-18
        var order = CreateDesignApprovedOrder(
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["M"] = 60m, ["L"] = 40m }),
                new OrderLineInput(OrderLineKind.Service, "Delivery", 1m, "job", 200m),
            ],
            sampleRequired: true);

        var result = order.Apply(
            "auto-start-sample",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(31)));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
        var ticketEvents = result.Value.OfType<SampleTicketCreatedEvent>().ToList();
        ticketEvents.Count.ShouldBe(2);
        ticketEvents.ShouldContain(e => e.Floor == 2 && e.OrderLineId == order.Lines[0].Id);
        ticketEvents.ShouldContain(e => e.Floor == 6 && e.OrderLineId == order.Lines[1].Id);
    }

    private static Order CreateSampleInProductionOrder(IReadOnlyList<OrderLineInput>? lines = null)
    {
        var order = CreateDesignApprovedOrder(lines, sampleRequired: true);
        order.Apply(
            "auto-start-sample",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(31)))
            .IsSuccess.ShouldBeTrue();
        return order;
    }

    private static Order CreateAwaitingSampleApprovalOrder(IReadOnlyList<OrderLineInput>? lines = null)
    {
        var order = CreateSampleInProductionOrder(lines);
        order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddMinutes(40),
                TicketFloor: 2,
                TicketHasPhoto: true,
                AllSampleTicketsReady: true))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "mark-sample-presented",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt.AddMinutes(50)))
            .IsSuccess.ShouldBeTrue();
        return order;
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void MarkSampleReady_WithoutPhoto_ReturnsPhotoRequired()
    {
        // UT-07-05
        var order = CreateSampleInProductionOrder();

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddMinutes(40),
                TicketFloor: 2,
                TicketHasPhoto: false,
                AllSampleTicketsReady: true));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_SAMPLE_PHOTO_REQUIRED");
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void MarkSampleReady_ByPrintLeadOnGarmentOrder_ReturnsForbidden()
    {
        // UT-07-06
        var order = CreateSampleInProductionOrder(
            [new OrderLineInput(
                OrderLineKind.Garment,
                "T-shirt",
                100m,
                "pcs",
                50m,
                SizeBreakdown: new Dictionary<string, decimal> { ["M"] = 100m })]);

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddMinutes(40),
                TicketFloor: 6,
                TicketHasPhoto: true,
                AllSampleTicketsReady: true));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("AUTH_FORBIDDEN");
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void MarkSampleReady_ByAssignedOperator_Allowed()
    {
        // UT-07-07
        var order = CreateSampleInProductionOrder();

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintOperator,
                PrintOperatorId,
                ActionAt.AddMinutes(40),
                TicketFloor: 2,
                TicketHasPhoto: true,
                IsTicketAssignedToActor: true,
                AllSampleTicketsReady: true));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleReady);
        result.Value.OfType<SampleReadyEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void MarkSampleReady_ByUnassignedOperator_ReturnsForbidden()
    {
        // UT-07-08
        var order = CreateSampleInProductionOrder();

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintOperator,
                PrintOperatorId,
                ActionAt.AddMinutes(40),
                TicketFloor: 2,
                TicketHasPhoto: true,
                IsTicketAssignedToActor: false,
                AllSampleTicketsReady: true));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("AUTH_FORBIDDEN");
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void SampleDecisionApproved_MovesToSampleApproved()
    {
        // UT-07-09
        var order = CreateAwaitingSampleApprovalOrder();

        var result = order.Apply(
            "log-sample-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(60),
                Decision: ClientDecision.Approved,
                ClientContact: "Ato Abebe"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleApproved);
        order.ApprovalLogs.ShouldContain(l =>
            l.Gate == ApprovalGate.Sample
            && l.Decision == ClientDecision.Approved
            && l.ClientContact == "Ato Abebe");
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void SampleChangesSampleScope_ReturnsToSampleInProductionWithNewTickets()
    {
        // UT-07-10
        var order = CreateAwaitingSampleApprovalOrder(
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["M"] = 100m }),
            ]);
        var bannerLineId = order.Lines[0].Id;

        var result = order.Apply(
            "log-sample-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(60),
                Decision: ClientDecision.ChangesRequested,
                Notes: "Darker ink",
                SampleScope: SampleChangeScope.Sample,
                TargetLineIds: [bannerLineId]));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
        order.SampleRevisions.ShouldBe(1);
        var ticketEvent = result.Value.OfType<SampleTicketCreatedEvent>().ShouldHaveSingleItem();
        ticketEvent.OrderLineId.ShouldBe(bannerLineId);
        ticketEvent.Floor.ShouldBe(2);
        ticketEvent.Notes.ShouldBe("Darker ink");
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void SampleChangesDesignScope_ReturnsToDesignAndResetsApproval()
    {
        // UT-07-11
        var order = CreateAwaitingSampleApprovalOrder();
        order.Proofs.ShouldContain(p => p.IsApproved);

        var result = order.Apply(
            "log-sample-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(60),
                Decision: ClientDecision.ChangesRequested,
                Notes: "Redesign logo layout",
                SampleScope: SampleChangeScope.Design));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
        order.DesignRevisions.ShouldBe(1);
        order.Proofs.ShouldAllBe(p => !p.IsApproved);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void AuthorizeMassProduction_FromAwaitingSampleApproval_ReturnsInvalidTransition()
    {
        // UT-07-12
        var order = CreateAwaitingSampleApprovalOrder();

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(65)));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        order.Status.ShouldBe(OrderStatus.AwaitingSampleApproval);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void StartSampleActions_FromAwaitingDesignApproval_ReturnInvalidTransition()
    {
        // UT-07-13
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                ActionAt.AddMinutes(40),
                TicketFloor: 2,
                TicketHasPhoto: true,
                AllSampleTicketsReady: true));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        order.Status.ShouldBe(OrderStatus.AwaitingDesignApproval);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void MarkSampleReady_FirstOfTwoTickets_OrderStaysSampleInProduction()
    {
        // UT-07-19
        var order = CreateSampleInProductionOrder(
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["M"] = 100m }),
            ]);

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.PrintOperator,
                PrintOperatorId,
                ActionAt.AddMinutes(40),
                TicketFloor: 2,
                TicketHasPhoto: true,
                IsTicketAssignedToActor: true,
                AllSampleTicketsReady: false));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleInProduction);
        result.Value.OfType<SampleReadyEvent>().ShouldBeEmpty();
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void MarkSampleReady_LastTicket_MovesOrderToSampleReady()
    {
        // UT-07-20
        var order = CreateSampleInProductionOrder(
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["M"] = 100m }),
            ]);

        var result = order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.GarmentOperator,
                GarmentOperatorId,
                ActionAt.AddMinutes(45),
                TicketFloor: 6,
                TicketHasPhoto: true,
                IsTicketAssignedToActor: true,
                AllSampleTicketsReady: true));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.SampleReady);
        var readyEvent = result.Value.OfType<SampleReadyEvent>().ShouldHaveSingleItem();
        readyEvent.OrderId.ShouldBe(order.Id);
        readyEvent.UserId.ShouldBe(GarmentOperatorId);
    }
}
