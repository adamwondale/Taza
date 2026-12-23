using Taza.Domain.Common;

namespace Taza.Domain.Billing;

public sealed class RefundDecision
{
    private RefundDecision()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public RefundDecisionType Decision { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid? RefundPaymentId { get; private set; }

    public Guid DecidedByUserId { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    public static Result<RefundDecision> Create(
        Guid orderId,
        RefundDecisionType decision,
        string? reason,
        Guid? refundPaymentId,
        Guid decidedByUserId,
        DateTimeOffset decidedAt)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<RefundDecision>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<RefundDecision>(new DomainError(
                "PAYMENT_REASON_REQUIRED",
                "A reason is required for a refund decision."));
        }

        var refundDecision = new RefundDecision
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Decision = decision,
            Reason = reason.Trim(),
            RefundPaymentId = refundPaymentId,
            DecidedByUserId = decidedByUserId,
            DecidedAt = decidedAt,
        };

        return Result.Success(refundDecision);
    }
}
