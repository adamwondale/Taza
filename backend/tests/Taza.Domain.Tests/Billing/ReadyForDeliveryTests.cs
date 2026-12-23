using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Billing;

public sealed class ReadyForDeliveryTests
{
    private static readonly Guid ClientId = Guid.CreateVersion7();
    private static readonly Guid FirstManagerId = Guid.CreateVersion7();
    private static readonly Guid SecondManagerId = Guid.CreateVersion7();
    private static readonly Guid DesignerId = Guid.CreateVersion7();
    private static readonly Guid PrintLeadId = Guid.CreateVersion7();
    private static readonly Guid ProofFileId = Guid.CreateVersion7();
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 20);

    private static Order CreateSampleApprovedOrder(
        PaymentTerms paymentTerms = PaymentTerms.Credit,
        DepositGate depositGate = DepositGate.BeforeProduction)
    {
        var order = Order.Create(
            "TZ-2026-00918",
            ClientId,
            "Billing Gate Order",
            null,
            Deadline,
            paymentTerms,
            [new OrderLineInput(OrderLineKind.Print, "Poster", 100m, "pcs", 500m)],
            FirstManagerId,
            BaseTime,
            sampleRequired: false,
            depositPercent: paymentTerms == PaymentTerms.Deposit ? 50 : null,
            depositGate: depositGate).Value;

        order.Apply(
            "start-design",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(5), DesignerId: DesignerId, DepositSatisfied: true))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, DesignerId, BaseTime.AddMinutes(10), FileIds: [ProofFileId]))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "mark-proof-shared",
            new OrderActionContext(Role.FirstManager, FirstManagerId, BaseTime.AddMinutes(15), ShareChannel: ShareChannel.Telegram))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "log-design-decision",
            new OrderActionContext(Role.FirstManager, FirstManagerId, BaseTime.AddMinutes(20), Decision: ClientDecision.Approved, ClientContact: "Ato Kebede"))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "skip-sample",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(25), Reason: "Repeat order"))
            .IsSuccess.ShouldBeTrue();

        order.SetMaterialStatus(MaterialStatus.Ready);
        return order;
    }

    private static Order CreateProductionCompletedOrder(PaymentStatus paymentStatus)
    {
        var order = CreateSampleApprovedOrder(PaymentTerms.Credit);
        order.Apply(
            "authorize-mass-production",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(30), DepositSatisfied: true))
            .IsSuccess.ShouldBeTrue();
        order.Apply(
            "report-production-complete",
            new OrderActionContext(
                Role.PrintLead,
                PrintLeadId,
                BaseTime.AddMinutes(60),
                TicketFloor: 2,
                TicketGoodQty: 100m,
                TicketTargetQty: 100m,
                AllMassTicketsCompleted: true))
            .IsSuccess.ShouldBeTrue();

        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
        order.SetPaymentStatus(paymentStatus);
        return order;
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void ProductionCompleted_PaidInFull_AutoMovesToReadyForDelivery()
    {
        // UT-09-18
        var order = CreateProductionCompletedOrder(PaymentStatus.Paid);

        var result = order.Apply(
            "auto-ready-for-delivery",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(90)));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.History.Last().Action.ShouldBe("auto-ready-for-delivery");
        order.History.Last().ToStatus.ShouldBe(OrderStatus.ReadyForDelivery);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void ProductionCompleted_CreditAuthorized_AutoMovesToReadyForDelivery()
    {
        // UT-09-19 (AT-10)
        var order = CreateProductionCompletedOrder(PaymentStatus.CreditAuthorized);

        var result = order.Apply(
            "auto-ready-for-delivery",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(90)));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.History.Last().Action.ShouldBe("auto-ready-for-delivery");
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void ProductionCompleted_Partial_StaysCompleted()
    {
        // UT-09-20
        var order = CreateProductionCompletedOrder(PaymentStatus.Partial);

        var result = order.Apply(
            "auto-ready-for-delivery",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(90)));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void FullUpfront_BeforeProduction_Unpaid_BlocksAuthorizeMassProduction()
    {
        var order = CreateSampleApprovedOrder(PaymentTerms.FullUpfront, DepositGate.BeforeProduction);

        var result = order.Apply(
            "authorize-mass-production",
            new OrderActionContext(Role.SecondManager, SecondManagerId, BaseTime.AddMinutes(30), DepositSatisfied: false));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("ORDER_DEPOSIT_NOT_RECEIVED");
        order.Status.ShouldBe(OrderStatus.SampleApproved);
    }
}
