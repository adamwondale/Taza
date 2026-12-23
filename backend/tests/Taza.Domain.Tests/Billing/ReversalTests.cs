using Shouldly;
using Taza.Domain.Billing;

namespace Taza.Domain.Tests.Billing;

public sealed class ReversalTests
{
    private static readonly Guid OrderId = Guid.CreateVersion7();
    private static readonly Guid ActorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Phase", "P09")]
    public void Reverse_WithoutReason_ReturnsReasonRequired()
    {
        // UT-09-29
        var original = Payment.CreateReceipt(
            OrderId,
            50_000m,
            collectable: 50_000m,
            PaymentMethod.Cash,
            "CASH-001",
            bankName: null,
            chequeNo: null,
            receivedAt: BaseTime,
            attachmentId: null,
            recordedByUserId: ActorId,
            createdAt: BaseTime).Value;

        var result = Payment.CreateReversal(original, "   ", ActorId, BaseTime.AddHours(1));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("PAYMENT_REASON_REQUIRED");
    }
}
