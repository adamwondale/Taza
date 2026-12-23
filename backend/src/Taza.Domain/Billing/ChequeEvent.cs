namespace Taza.Domain.Billing;

public sealed class ChequeEvent
{
    private ChequeEvent()
    {
    }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    public ChequeStatus Status { get; private set; }

    public string? Reason { get; private set; }

    public Guid RecordedByUserId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    internal static ChequeEvent Create(
        Guid paymentId,
        ChequeStatus status,
        string? reason,
        Guid recordedByUserId,
        DateTimeOffset recordedAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            PaymentId = paymentId,
            Status = status,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            RecordedByUserId = recordedByUserId,
            RecordedAt = recordedAt,
        };
}
