using Shouldly;
using Taza.Domain.Billing;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Billing;

public sealed class PaymentRulesTests
{
    private static readonly Guid OrderId = Guid.CreateVersion7();
    private static readonly Guid ActorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static DateOnly Today => new(2026, 12, 10);

    private static Payment CreateReceipt(
        decimal amount,
        PaymentMethod method,
        string reference = "REF-001",
        decimal collectable = 50_000m,
        DateTimeOffset? at = null)
    {
        var timestamp = at ?? BaseTime;
        var result = Payment.CreateReceipt(
            OrderId,
            amount,
            collectable,
            method,
            reference,
            bankName: method == PaymentMethod.Cash ? null : "CBE",
            chequeNo: method == PaymentMethod.Cheque ? "CHQ-1001" : null,
            receivedAt: timestamp,
            attachmentId: null,
            recordedByUserId: ActorId,
            createdAt: timestamp);
        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        return result.Value;
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void NoPayments_IsUnpaid()
    {
        // UT-09-01
        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Unpaid);
        summary.Paid.ShouldBe(0m);
        summary.Pending.ShouldBe(0m);
        summary.Balance.ShouldBe(50_000m);
        summary.Collectable.ShouldBe(50_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void PartialCash_IsPartial()
    {
        // UT-09-02
        var cash = CreateReceipt(20_000m, PaymentMethod.Cash, "CASH-1");

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cash],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Partial);
        summary.Paid.ShouldBe(20_000m);
        summary.Pending.ShouldBe(0m);
        summary.Balance.ShouldBe(30_000m);
        summary.Collectable.ShouldBe(30_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void FullBankTransfer_IsPaid()
    {
        // UT-09-03
        var transfer = CreateReceipt(50_000m, PaymentMethod.BankTransfer, "FT-123");

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [transfer],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Paid);
        summary.Paid.ShouldBe(50_000m);
        summary.Pending.ShouldBe(0m);
        summary.Balance.ShouldBe(0m);
        summary.Collectable.ShouldBe(0m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void ReceivedCheque_NotCounted()
    {
        // UT-09-04 (AT-11)
        var cheque = CreateReceipt(50_000m, PaymentMethod.Cheque, "CHQ-1");

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cheque],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Unpaid);
        summary.Paid.ShouldBe(0m);
        summary.Balance.ShouldBe(50_000m);
        summary.Pending.ShouldBe(50_000m);
        summary.Collectable.ShouldBe(0m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void ClearedCheque_Counted()
    {
        // UT-09-05
        var cheque = CreateReceipt(50_000m, PaymentMethod.Cheque, "CHQ-2");
        cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(1)).IsSuccess.ShouldBeTrue();
        cheque.AppendChequeEvent(ChequeStatus.Cleared, null, ActorId, BaseTime.AddHours(2)).IsSuccess.ShouldBeTrue();

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cheque],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Paid);
        summary.Paid.ShouldBe(50_000m);
        summary.Pending.ShouldBe(0m);
        summary.Balance.ShouldBe(0m);
        summary.Collectable.ShouldBe(0m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void BouncedCheque_NeverCounts()
    {
        // UT-09-06
        var cheque = CreateReceipt(50_000m, PaymentMethod.Cheque, "CHQ-3");
        cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(1)).IsSuccess.ShouldBeTrue();
        cheque.AppendChequeEvent(ChequeStatus.Bounced, "Insufficient funds", ActorId, BaseTime.AddHours(2)).IsSuccess.ShouldBeTrue();

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cheque],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Unpaid);
        summary.Paid.ShouldBe(0m);
        summary.Pending.ShouldBe(0m);
        summary.Balance.ShouldBe(50_000m);
        summary.Collectable.ShouldBe(50_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void Reversal_SubtractsAmount()
    {
        // UT-09-07
        var cash = CreateReceipt(50_000m, PaymentMethod.Cash, "CASH-FULL");
        var reversalResult = Payment.CreateReversal(cash, "Partial adjustment", ActorId, BaseTime.AddHours(1), 10_000m);
        reversalResult.IsSuccess.ShouldBeTrue(reversalResult.Error?.Message);

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cash, reversalResult.Value],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.Partial);
        summary.Paid.ShouldBe(40_000m);
        summary.Balance.ShouldBe(10_000m);
        summary.Collectable.ShouldBe(10_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void CreditAuthorized_NotPaid_IsCreditAuthorized()
    {
        // UT-09-08
        var dueDate = Today.AddDays(30);
        var creditResult = CreditAuthorization.Create(
            OrderId,
            50_000m,
            orderBalance: 50_000m,
            dueDate,
            "Approved credit terms",
            clientCreditLimit: null,
            otherCreditExposure: 0m,
            authorizedByUserId: ActorId,
            authorizedAt: BaseTime);
        creditResult.IsSuccess.ShouldBeTrue(creditResult.Error?.Message);

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [],
            creditResult.Value,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.CreditAuthorized);
        summary.Balance.ShouldBe(50_000m);
    }

    private sealed class TestTimeProvider(DateTimeOffset startUtc) : TimeProvider
    {
        private DateTimeOffset _now = startUtc;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void CreditPastDueWithBalance_IsOverdue()
    {
        // UT-09-09
        var clock = new TestTimeProvider(BaseTime);
        var dueDate = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(30);
        var creditResult = CreditAuthorization.Create(
            OrderId,
            50_000m,
            orderBalance: 50_000m,
            dueDate,
            "Approved credit terms",
            clientCreditLimit: null,
            otherCreditExposure: 0m,
            authorizedByUserId: ActorId,
            authorizedAt: clock.GetUtcNow());
        creditResult.IsSuccess.ShouldBeTrue(creditResult.Error?.Message);

        clock.Advance(TimeSpan.FromDays(31));
        var afterDue = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ReadyForDelivery,
            [],
            creditResult.Value,
            refundDecision: null,
            afterDue);

        summary.Status.ShouldBe(PaymentStatus.Overdue);
        summary.Balance.ShouldBe(50_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void CancelledWithMoneyNoDecision_IsRefundDue()
    {
        // UT-09-10
        var deposit = CreateReceipt(25_000m, PaymentMethod.Cash, "CASH-DEP");

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.Cancelled,
            [deposit],
            credit: null,
            refundDecision: null,
            Today);

        summary.Status.ShouldBe(PaymentStatus.RefundDue);
        summary.Paid.ShouldBe(25_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void PendingCheque_HoldsCollectable()
    {
        // UT-09-22
        var cheque = CreateReceipt(30_000m, PaymentMethod.Cheque, "CHQ-HOLD");

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cheque],
            credit: null,
            refundDecision: null,
            Today);

        summary.Paid.ShouldBe(0m);
        summary.Balance.ShouldBe(50_000m);
        summary.Pending.ShouldBe(30_000m);
        summary.Collectable.ShouldBe(20_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void BouncedCheque_ReleasesPending()
    {
        // UT-09-24
        var cheque = CreateReceipt(30_000m, PaymentMethod.Cheque, "CHQ-BOUNCE");
        cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(1)).IsSuccess.ShouldBeTrue();
        cheque.AppendChequeEvent(ChequeStatus.Bounced, "Signature mismatch", ActorId, BaseTime.AddHours(2)).IsSuccess.ShouldBeTrue();

        var summary = PaymentRules.Calculate(
            50_000m,
            OrderStatus.ProductionCompleted,
            [cheque],
            credit: null,
            refundDecision: null,
            Today);

        summary.Pending.ShouldBe(0m);
        summary.Collectable.ShouldBe(50_000m);
    }
}
