namespace Taza.Domain.Orders;

public sealed class ApprovalLog
{
    private ApprovalLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public ApprovalGate Gate { get; private set; }

    public Guid? ProofId { get; private set; }

    public ShareChannel? SharedChannel { get; private set; }

    public DateTimeOffset? SharedAt { get; private set; }

    public ClientDecision? Decision { get; private set; }

    public string? ClientContact { get; private set; }

    public string? Notes { get; private set; }

    public Guid? EvidenceFileId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset At { get; private set; }

    internal static ApprovalLog CreateShare(
        Guid orderId,
        ApprovalGate gate,
        Guid? proofId,
        ShareChannel channel,
        Guid userId,
        DateTimeOffset at) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Gate = gate,
            ProofId = proofId,
            SharedChannel = channel,
            SharedAt = at,
            UserId = userId,
            At = at,
        };

    internal static ApprovalLog CreateDecision(
        Guid orderId,
        ApprovalGate gate,
        Guid? proofId,
        ClientDecision decision,
        string? clientContact,
        string? notes,
        Guid? evidenceFileId,
        Guid userId,
        DateTimeOffset at) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Gate = gate,
            ProofId = proofId,
            Decision = decision,
            ClientContact = string.IsNullOrWhiteSpace(clientContact) ? null : clientContact.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            EvidenceFileId = evidenceFileId,
            UserId = userId,
            At = at,
        };
}
