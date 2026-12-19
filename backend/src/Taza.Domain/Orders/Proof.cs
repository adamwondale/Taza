using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed class Proof
{
    private Proof()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public int Version { get; private set; }

    public Guid UploadedBy { get; private set; }

    public List<Guid> FileIds { get; private set; } = [];

    public bool IsApproved { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static Proof Create(
        Guid orderId,
        int version,
        Guid uploadedBy,
        IReadOnlyList<Guid> fileIds,
        DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Version = version,
            UploadedBy = uploadedBy,
            FileIds = fileIds.Where(id => id != Guid.Empty).Distinct().ToList(),
            IsApproved = false,
            CreatedAt = createdAt,
        };

    public Result EnsureDeletable() =>
        IsApproved
            ? Result.Failure(new DomainError("ORDER_LOCKED", "Approved proofs cannot be deleted."))
            : Result.Success();

    internal void MarkApproved() => IsApproved = true;

    internal void ClearApproval() => IsApproved = false;
}
