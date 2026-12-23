using Shouldly;
using Taza.Domain.Billing;

namespace Taza.Domain.Tests.Billing;

public sealed class ChequeStatusTests
{
    private static readonly Guid OrderId = Guid.CreateVersion7();
    private static readonly Guid ActorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static Payment CreateChequePayment()
    {
        var result = Payment.CreateReceipt(
            OrderId,
            25_000m,
            collectable: 50_000m,
            PaymentMethod.Cheque,
            "CHQ-REF-1",
            bankName: "Awash Bank",
            chequeNo: "001234",
            receivedAt: BaseTime,
            attachmentId: null,
            recordedByUserId: ActorId,
            createdAt: BaseTime);
        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        return result.Value;
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void ClearedThenDeposited_ReturnsInvalidStatus()
    {
        // UT-09-15
        var cheque = CreateChequePayment();
        cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(1)).IsSuccess.ShouldBeTrue();
        cheque.AppendChequeEvent(ChequeStatus.Cleared, null, ActorId, BaseTime.AddHours(2)).IsSuccess.ShouldBeTrue();

        var invalid = cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(3));

        invalid.IsSuccess.ShouldBeFalse();
        invalid.Error!.Code.ShouldBe("PAYMENT_CHEQUE_INVALID_STATUS");
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void Bounced_WithoutReason_ReturnsReasonRequired()
    {
        // UT-09-27
        var cheque = CreateChequePayment();
        cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(1)).IsSuccess.ShouldBeTrue();

        var bounce = cheque.AppendChequeEvent(ChequeStatus.Bounced, "   ", ActorId, BaseTime.AddHours(2));

        bounce.IsSuccess.ShouldBeFalse();
        bounce.Error!.Code.ShouldBe("PAYMENT_REASON_REQUIRED");
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void Events_AreAppendOnly_CurrentStatusIsLatest()
    {
        // UT-09-28
        var cheque = CreateChequePayment();
        cheque.AppendChequeEvent(ChequeStatus.Deposited, null, ActorId, BaseTime.AddHours(1)).IsSuccess.ShouldBeTrue();
        cheque.AppendChequeEvent(ChequeStatus.Cleared, null, ActorId, BaseTime.AddHours(2)).IsSuccess.ShouldBeTrue();

        cheque.ChequeEvents.Count.ShouldBe(3);
        cheque.GetCurrentChequeStatus().ShouldBe(ChequeStatus.Cleared);
        cheque.ChequeEvents.Select(e => e.Status).ShouldBe(
            [ChequeStatus.Received, ChequeStatus.Deposited, ChequeStatus.Cleared]);
    }
}
