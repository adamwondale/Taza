using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed partial class OrderStateMachineTests
{
    private static readonly Guid Designer1Id = Guid.Parse("44444444-4444-4444-4444-444444444441");
    private static readonly Guid Designer2Id = Guid.Parse("44444444-4444-4444-4444-444444444442");
    private static readonly Guid ProofFileId = Guid.Parse("55555555-5555-5555-5555-555555555551");

    private static Order CreateDepositOrder(DepositGate gate) =>
        Order.Create(
            "TZ-2026-00031",
            ClientId,
            "Deposit Gate Order",
            null,
            Deadline,
            PaymentTerms.Deposit,
            [new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 100m, "sheet", 10m)],
            FirstManagerId,
            CreatedAt,
            depositPercent: 50,
            depositGate: gate).Value;

    private static Order CreateDesignInProgressOrder(Guid? designerId = null)
    {
        var order = CreatePendingOrder();
        order.Apply(
            "start-design",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, DesignerId: designerId))
            .IsSuccess.ShouldBeTrue();
        return order;
    }

    private static Order CreateProofUploadedOrder()
    {
        var order = CreateDesignInProgressOrder(Designer1Id);
        order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer1Id, ActionAt.AddMinutes(10), FileIds: [ProofFileId]))
            .IsSuccess.ShouldBeTrue();
        return order;
    }

    private static Order CreateAwaitingDesignApprovalOrder()
    {
        var order = CreateProofUploadedOrder();
        order.Apply(
            "mark-proof-shared",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(20),
                ShareChannel: ShareChannel.Telegram))
            .IsSuccess.ShouldBeTrue();
        return order;
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void StartDesign_FromPendingReview_BySecondManager_MovesToDesignInProgress()
    {
        // UT-04-01
        var order = CreatePendingOrder();

        var result = order.Apply(
            "start-design",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt, DesignerId: Designer1Id));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
        order.AssignedDesignerId.ShouldBe(Designer1Id);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void StartDesign_ByFirstManager_ReturnsForbidden()
    {
        // UT-04-02
        var order = CreatePendingOrder();

        var result = order.Apply(
            "start-design",
            new OrderActionContext(Role.FirstManager, FirstManagerId, ActionAt, DesignerId: Designer1Id));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("AUTH_FORBIDDEN");
        order.Status.ShouldBe(OrderStatus.PendingReview);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void StartDesign_DepositBeforeDesignNotSatisfied_ReturnsDepositNotReceived()
    {
        // UT-04-03
        var order = CreateDepositOrder(DepositGate.BeforeDesign);
        var depositPolicy = new DefaultDepositPolicy();
        var depositSatisfied = depositPolicy.IsSatisfied(order);

        depositSatisfied.ShouldBeFalse();

        var result = order.Apply(
            "start-design",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt,
                DesignerId: Designer1Id,
                DepositSatisfied: depositSatisfied));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_DEPOSIT_NOT_RECEIVED");
        order.Status.ShouldBe(OrderStatus.PendingReview);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void StartDesign_DepositGateBeforeProduction_Allowed()
    {
        // UT-04-04
        var order = CreateDepositOrder(DepositGate.BeforeProduction);
        var depositPolicy = new DefaultDepositPolicy();
        var depositSatisfied = depositPolicy.IsSatisfied(order);

        depositSatisfied.ShouldBeTrue();

        var result = order.Apply(
            "start-design",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt,
                DesignerId: Designer1Id,
                DepositSatisfied: depositSatisfied));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void UploadProof_WithNoFiles_ReturnsProofFileRequired()
    {
        // UT-04-05
        var order = CreateDesignInProgressOrder(Designer1Id);

        var result = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer1Id, ActionAt.AddMinutes(10), FileIds: []));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_PROOF_FILE_REQUIRED");
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void UploadProof_ByAssignedDesigner_MovesToProofUploaded()
    {
        // UT-04-06
        var order = CreateDesignInProgressOrder(Designer1Id);

        var result = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer1Id, ActionAt.AddMinutes(10), FileIds: [ProofFileId]));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ProofUploaded);
        order.Proofs.Count.ShouldBe(1);
        order.Proofs[0].Version.ShouldBe(1);
        order.Proofs[0].FileIds.ShouldBe([ProofFileId]);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void MarkProofShared_MovesToAwaitingDesignApproval()
    {
        // UT-04-07
        var order = CreateProofUploadedOrder();

        var result = order.Apply(
            "mark-proof-shared",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(20),
                ShareChannel: ShareChannel.Telegram));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.AwaitingDesignApproval);
        order.ApprovalLogs.ShouldContain(l =>
            l.Gate == ApprovalGate.Design
            && l.SharedChannel == ShareChannel.Telegram
            && l.SharedAt == ActionAt.AddMinutes(20));
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void DesignDecisionApproved_MovesToDesignApproved()
    {
        // UT-04-08
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(30),
                Decision: ClientDecision.Approved,
                ClientContact: "Ato Abebe"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DesignApproved);
        order.Proofs.Single().IsApproved.ShouldBeTrue();
        order.ApprovalLogs.ShouldContain(l =>
            l.Decision == ClientDecision.Approved && l.ClientContact == "Ato Abebe");
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void DesignDecisionChangesRequested_ReturnsToDesignAndIncrementsRevision()
    {
        // UT-04-09
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(30),
                Decision: ClientDecision.ChangesRequested,
                Notes: "Bigger logo"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
        order.DesignRevisions.ShouldBe(1);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void DesignDecisionChangesRequested_WithoutNotes_ReturnsNotesRequired()
    {
        // UT-04-10
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(30),
                Decision: ClientDecision.ChangesRequested,
                Notes: "   "));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_NOTES_REQUIRED");
        order.Status.ShouldBe(OrderStatus.AwaitingDesignApproval);
        order.DesignRevisions.ShouldBe(0);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void DesignDecisionRejected_WithHoldOutcome_MovesToOnHold()
    {
        // UT-04-11
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(30),
                Reason: "Client undecided",
                Decision: ClientDecision.Rejected,
                RejectOutcome: DesignRejectOutcome.Hold));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.OnHold);
        order.PreviousStatus.ShouldBe(OrderStatus.AwaitingDesignApproval);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void DesignDecisionRejected_WithCancelOutcome_BySecondManager_MovesToCancelled()
    {
        // UT-04-12
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddMinutes(30),
                Reason: "Client cancelled",
                Decision: ClientDecision.Rejected,
                RejectOutcome: DesignRejectOutcome.Cancel));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Cancelled);
        order.PreviousStatus.ShouldBeNull();
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void DesignDecisionRejected_WithCancelOutcome_ByFirstManager_ReturnsForbidden()
    {
        // UT-04-13
        var order = CreateAwaitingDesignApprovalOrder();

        var result = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(30),
                Reason: "Cancel attempt",
                Decision: ClientDecision.Rejected,
                RejectOutcome: DesignRejectOutcome.Cancel));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("AUTH_FORBIDDEN");
        order.Status.ShouldBe(OrderStatus.AwaitingDesignApproval);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void NonDecisionActions_InAwaitingDesignApproval_ReturnInvalidTransition()
    {
        // UT-04-14
        var order = CreateAwaitingDesignApprovalOrder();

        var uploadResult = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer1Id, ActionAt.AddMinutes(30), FileIds: [ProofFileId]));
        var shareResult = order.Apply(
            "mark-proof-shared",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddMinutes(31),
                ShareChannel: ShareChannel.Telegram));

        uploadResult.IsSuccess.ShouldBeFalse();
        uploadResult.Error.ShouldNotBeNull();
        uploadResult.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");

        shareResult.IsSuccess.ShouldBeFalse();
        shareResult.Error.ShouldNotBeNull();
        shareResult.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void UploadProof_ByOtherDesigner_ReturnsNotAssigned()
    {
        // UT-04-22
        var order = CreateDesignInProgressOrder(Designer1Id);

        var result = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer2Id, ActionAt.AddMinutes(10), FileIds: [ProofFileId]));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_NOT_ASSIGNED");
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void UploadProof_OnUnassignedOrder_ByDesigner_ReturnsNotAssigned()
    {
        // UT-04-23
        var order = CreateDesignInProgressOrder(designerId: null);

        var result = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, Designer1Id, ActionAt.AddMinutes(10), FileIds: [ProofFileId]));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_NOT_ASSIGNED");
        order.Status.ShouldBe(OrderStatus.DesignInProgress);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void UploadProof_BySecondManagerOnBehalf_Allowed()
    {
        // UT-04-24
        var order = CreateDesignInProgressOrder(Designer1Id);

        var result = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddMinutes(10), FileIds: [ProofFileId]));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ProofUploaded);
    }

    [Fact]
    [Trait("Phase", "P04")]
    public void Actions_DepositBeforeDesignNotSatisfied_ReportsStartDesignBlocked()
    {
        // UT-04-25
        var order = CreateDepositOrder(DepositGate.BeforeDesign);
        var depositPolicy = new DefaultDepositPolicy();

        var actions = OrderStateMachine.Actions(order, Role.SecondManager, SecondManagerId, depositPolicy);

        actions.AllowedActions.ShouldNotContain("start-design");
        actions.BlockedActions.ShouldContain(new BlockedAction("start-design", "ORDER_DEPOSIT_NOT_RECEIVED"));
    }
}
