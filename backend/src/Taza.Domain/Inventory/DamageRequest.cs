using Taza.Domain.Common;

namespace Taza.Domain.Inventory;

public sealed class DamageRequest
{
    private DamageRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid LocationId { get; private set; }

    public decimal Quantity { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid PhotoFileId { get; private set; }

    public DamageRequestStatus Status { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionNote { get; private set; }

    public Guid? MovementId { get; private set; }

    public static Result<DamageRequest> Create(
        Guid itemId,
        Guid locationId,
        decimal quantity,
        string reason,
        Guid photoFileId,
        Guid requestedBy,
        DateTimeOffset requestedAt)
    {
        if (quantity <= 0m)
        {
            return Result.Failure<DamageRequest>(
                new DomainError("VALIDATION_FAILED", "Damage quantity must be greater than zero."));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<DamageRequest>(
                new DomainError("VALIDATION_FAILED", "Damage reason is required."));
        }

        if (photoFileId == Guid.Empty)
        {
            return Result.Failure<DamageRequest>(
                new DomainError("VALIDATION_FAILED", "A photo is required for a damage request."));
        }

        return Result.Success(new DamageRequest
        {
            Id = Guid.CreateVersion7(),
            ItemId = itemId,
            LocationId = locationId,
            Quantity = quantity,
            Reason = reason.Trim(),
            PhotoFileId = photoFileId,
            Status = DamageRequestStatus.Pending,
            RequestedBy = requestedBy,
            RequestedAt = requestedAt,
        });
    }

    public Result<StockPostResult> Approve(
        ItemLocation location,
        string itemCode,
        string locationCode,
        Guid decidedBy,
        DateTimeOffset at,
        string? note)
    {
        if (Status != DamageRequestStatus.Pending)
        {
            return Result.Failure<StockPostResult>(
                new DomainError("STOCK_DAMAGE_NOT_PENDING", "Damage request has already been decided."));
        }

        var postResult = StockLedger.Post(
            location,
            new StockPostRequest(
                ItemCode: itemCode,
                LocationCode: locationCode,
                Type: StockMovementType.Damage,
                Quantity: Quantity,
                At: at,
                Reference: $"DMG-{Id:N}",
                Reason: Reason,
                ApprovedBy: decidedBy,
                MovementDate: DateOnly.FromDateTime(at.UtcDateTime)));

        if (!postResult.IsSuccess)
        {
            return postResult;
        }

        Status = DamageRequestStatus.Approved;
        DecidedBy = decidedBy;
        DecidedAt = at;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MovementId = postResult.Value.Movement.Id;
        return postResult;
    }

    public Result Reject(Guid decidedBy, DateTimeOffset at, string? note)
    {
        if (Status != DamageRequestStatus.Pending)
        {
            return Result.Failure(
                new DomainError("STOCK_DAMAGE_NOT_PENDING", "Damage request has already been decided."));
        }

        Status = DamageRequestStatus.Rejected;
        DecidedBy = decidedBy;
        DecidedAt = at;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        return Result.Success();
    }
}
