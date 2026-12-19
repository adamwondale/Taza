using Taza.Domain.Common;

namespace Taza.Domain.Inventory;

public sealed class StockTransfer
{
    private StockTransfer()
    {
    }

    public Guid Id { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid FromLocationId { get; private set; }

    public Guid ToLocationId { get; private set; }

    public decimal Quantity { get; private set; }

    public StockTransferStatus Status { get; private set; }

    public Guid OutMovementId { get; private set; }

    public Guid? InMovementId { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? ReceivedBy { get; private set; }

    public DateTimeOffset? ReceivedAt { get; private set; }

    public static Result<StockTransfer> Create(
        Guid itemId,
        Guid fromLocationId,
        Guid toLocationId,
        decimal quantity,
        Guid outMovementId,
        Guid createdBy,
        DateTimeOffset createdAt)
    {
        if (fromLocationId == toLocationId)
        {
            return Result.Failure<StockTransfer>(
                new DomainError("VALIDATION_FAILED", "Source and destination locations must be different."));
        }

        if (quantity <= 0m)
        {
            return Result.Failure<StockTransfer>(
                new DomainError("VALIDATION_FAILED", "Transfer quantity must be greater than zero."));
        }

        return Result.Success(new StockTransfer
        {
            Id = Guid.CreateVersion7(),
            ItemId = itemId,
            FromLocationId = fromLocationId,
            ToLocationId = toLocationId,
            Quantity = quantity,
            Status = StockTransferStatus.InTransit,
            OutMovementId = outMovementId,
            CreatedBy = createdBy,
            CreatedAt = createdAt,
        });
    }

    public Result MarkReceived(Guid inMovementId, Guid receivedBy, DateTimeOffset at)
    {
        if (Status != StockTransferStatus.InTransit)
        {
            return Result.Failure(
                new DomainError("STOCK_TRANSFER_NOT_PENDING", "Stock transfer has already been received."));
        }

        Status = StockTransferStatus.Received;
        InMovementId = inMovementId;
        ReceivedBy = receivedBy;
        ReceivedAt = at;
        return Result.Success();
    }
}
