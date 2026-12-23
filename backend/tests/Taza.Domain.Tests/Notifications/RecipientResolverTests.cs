using Shouldly;
using Taza.Domain.Notifications;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Notifications;

public sealed class RecipientResolverTests
{
    private static readonly Guid SmId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid FmId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid AccountantId = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Designer1Id = Guid.Parse("00000000-0000-0000-0000-000000000004");
    private static readonly Guid Designer2Id = Guid.Parse("00000000-0000-0000-0000-000000000005");
    private static readonly Guid PrintLeadId = Guid.Parse("00000000-0000-0000-0000-000000000006");
    private static readonly Guid GarmentLeadId = Guid.Parse("00000000-0000-0000-0000-000000000007");
    private static readonly Guid PrintOpId = Guid.Parse("00000000-0000-0000-0000-000000000008");
    private static readonly Guid GarmentOpId = Guid.Parse("00000000-0000-0000-0000-000000000009");
    private static readonly Guid AdminId = Guid.Parse("00000000-0000-0000-0000-000000000010");
    private static readonly Guid InactiveSmId = Guid.Parse("00000000-0000-0000-0000-000000000011");

    private static readonly IReadOnlyList<RecipientCandidate> Roster =
    [
        new(SmId, Role.SecondManager, null, true),
        new(SmId, Role.SecondManager, null, true), // duplicate to verify dedupe
        new(InactiveSmId, Role.SecondManager, null, false), // inactive to verify filter
        new(FmId, Role.FirstManager, null, true),
        new(AccountantId, Role.Accountant, null, true),
        new(Designer1Id, Role.Designer, null, true),
        new(Designer2Id, Role.Designer, null, true),
        new(PrintLeadId, Role.PrintLead, 2, true),
        new(GarmentLeadId, Role.GarmentLead, 6, true),
        new(PrintOpId, Role.PrintOperator, 2, true),
        new(GarmentOpId, Role.GarmentOperator, 6, true),
        new(AdminId, Role.SystemAdmin, null, true),
    ];

    [Fact]
    [Trait("Phase", "P11")]
    public void ProductionCompleted_ResolvesSmFmAccountant()
    {
        // UT-11-01
        var recipients = NotificationRecipientResolver.Resolve(
            NotificationTypes.ProductionCompleted,
            Roster,
            new RecipientContext());

        recipients.ShouldBe([SmId, FmId, AccountantId], ignoreOrder: true);
        recipients.Count.ShouldBe(3);
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void LowStockAtStore2F_IncludesPrintLeadNotGarmentLead()
    {
        // UT-11-02
        var recipients = NotificationRecipientResolver.Resolve(
            NotificationTypes.StockLow,
            Roster,
            new RecipientContext(LocationFloor: 2));

        recipients.ShouldBe([SmId, FmId, PrintLeadId], ignoreOrder: true);
        recipients.ShouldNotContain(GarmentLeadId);
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void SampleDecision_IncludesFloorLeadOfOrderFloor()
    {
        // UT-11-03
        var recipients = NotificationRecipientResolver.Resolve(
            NotificationTypes.ClientDecisionLogged,
            Roster,
            new RecipientContext(OrderFloor: 6, GateType: NotificationGateType.Sample));

        recipients.ShouldBe([SmId, GarmentLeadId], ignoreOrder: true);
        recipients.ShouldNotContain(PrintLeadId);
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void DesignDecision_IncludesAssignedDesigner()
    {
        // UT-11-04
        var recipients = NotificationRecipientResolver.Resolve(
            NotificationTypes.ClientDecisionLogged,
            Roster,
            new RecipientContext(AssignedDesignerId: Designer1Id, GateType: NotificationGateType.Design));

        recipients.ShouldBe([SmId, Designer1Id], ignoreOrder: true);
        recipients.ShouldNotContain(Designer2Id);
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void RemainingMatrixRows_ResolveExpectedRecipients()
    {
        NotificationRecipientResolver.Resolve(NotificationTypes.OrderCreated, Roster, new())
            .ShouldBe([SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.DesignerAssigned,
                Roster,
                new(AssignedDesignerId: Designer2Id))
            .ShouldBe([Designer2Id], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.DesignChangesRequested,
                Roster,
                new(AssignedDesignerId: Designer1Id))
            .ShouldBe([Designer1Id], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.ProofUploaded, Roster, new())
            .ShouldBe([FmId, SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.TicketCreated,
                Roster,
                new(TicketFloor: 2, AssignedWorkerIds: [PrintOpId]))
            .ShouldBe([PrintLeadId, PrintOpId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.TicketAssigned,
                Roster,
                new(TicketFloor: 6, AssignedWorkerIds: [GarmentOpId]))
            .ShouldBe([GarmentLeadId, GarmentOpId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.SampleReady, Roster, new())
            .ShouldBe([FmId, SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.SampleApproved, Roster, new())
            .ShouldBe([SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.ReadyForDelivery, Roster, new())
            .ShouldBe([FmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.StockOut,
                Roster,
                new(LocationFloor: 6))
            .ShouldBe([SmId, FmId, GarmentLeadId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.MaterialShortage,
                Roster,
                new(LocationFloor: 2))
            .ShouldBe([SmId, FmId, PrintLeadId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.DamageRequestPending, Roster, new())
            .ShouldBe([SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.DeadlineInTwoDays,
                Roster,
                new(CurrentAssigneeId: Designer1Id))
            .ShouldBe([FmId, SmId, Designer1Id], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.DeadlinePassed,
                Roster,
                new(CurrentAssigneeId: PrintLeadId))
            .ShouldBe([FmId, SmId, PrintLeadId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.ClientDecisionPending, Roster, new())
            .ShouldBe([FmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.PaymentReceived, Roster, new())
            .ShouldBe([AccountantId, SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(NotificationTypes.ChequeBounced, Roster, new())
            .ShouldBe([AccountantId, SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.CreditOverdue,
                Roster,
                new(DayOfWeekInEat: DayOfWeek.Monday))
            .ShouldBe([AccountantId, SmId], ignoreOrder: true);

        NotificationRecipientResolver.Resolve(
                NotificationTypes.CreditOverdue,
                Roster,
                new(DayOfWeekInEat: DayOfWeek.Tuesday))
            .ShouldBe([AccountantId], ignoreOrder: true);
    }
}
