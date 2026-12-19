using Taza.Domain.Common;

namespace Taza.Domain.Inventory;

public sealed record StockPostRequest(
    string ItemCode,
    string LocationCode,
    StockMovementType Type,
    decimal Quantity,
    DateTimeOffset At,
    decimal? UnitCost = null,
    Guid? OrderId = null,
    string? Reference = null,
    string? Reason = null,
    Guid? SupplierId = null,
    Guid? ApprovedBy = null,
    DateOnly? MovementDate = null);

public sealed record StockPostResult(StockMovement Movement, StockAlert? Alert);

public static class StockLedger
{
    public static Result<StockPostResult> Post(ItemLocation itemLocation, StockPostRequest request)
    {
        if (request.Type != StockMovementType.Adjustment && request.Quantity <= 0m)
        {
            return Result.Failure<StockPostResult>(
                new DomainError("VALIDATION_FAILED", "Quantity must be greater than zero."));
        }

        var onHand = itemLocation.OnHand;
        var reserved = itemLocation.Reserved;
        var available = itemLocation.Available;
        decimal newOnHand;
        decimal newReserved;
        decimal storedQuantity;

        switch (request.Type)
        {
            case StockMovementType.StockIn:
            case StockMovementType.Return:
            case StockMovementType.TransferIn:
                newOnHand = onHand + request.Quantity;
                newReserved = reserved;
                storedQuantity = request.Quantity;
                break;

            case StockMovementType.Reserve:
                if (request.Quantity > available)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_INSUFFICIENT", "Insufficient available stock to reserve."));
                }

                newOnHand = onHand;
                newReserved = reserved + request.Quantity;
                storedQuantity = request.Quantity;
                break;

            case StockMovementType.Release:
                if (request.Quantity > reserved)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Release quantity exceeds reserved stock."));
                }

                newOnHand = onHand;
                newReserved = reserved - request.Quantity;
                storedQuantity = -request.Quantity;
                break;

            case StockMovementType.Issue:
                if (onHand - request.Quantity < 0m)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Issue would result in negative on-hand stock."));
                }

                newOnHand = onHand - request.Quantity;
                newReserved = reserved - Math.Min(request.Quantity, reserved);
                storedQuantity = -request.Quantity;
                break;

            case StockMovementType.Damage:
                if (onHand - request.Quantity < 0m)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Damage would result in negative on-hand stock."));
                }

                newOnHand = onHand - request.Quantity;
                newReserved = reserved;
                storedQuantity = -request.Quantity;
                break;

            case StockMovementType.TransferOut:
                if (request.Quantity > available)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_INSUFFICIENT", "Insufficient available stock to transfer out."));
                }

                if (onHand - request.Quantity < 0m)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Transfer out would result in negative on-hand stock."));
                }

                newOnHand = onHand - request.Quantity;
                newReserved = reserved;
                storedQuantity = -request.Quantity;
                break;

            case StockMovementType.Adjustment:
                if (onHand + request.Quantity < 0m)
                {
                    return Result.Failure<StockPostResult>(
                        new DomainError("STOCK_NEGATIVE_NOT_ALLOWED", "Adjustment would result in negative on-hand stock."));
                }

                newOnHand = onHand + request.Quantity;
                newReserved = reserved;
                storedQuantity = request.Quantity;
                break;

            default:
                return Result.Failure<StockPostResult>(
                    new DomainError("VALIDATION_FAILED", $"Unsupported movement type: {request.Type}."));
        }

        var previousState = StockStateCalculator.Compute(available, itemLocation.ReorderLevel);
        itemLocation.ApplyBalances(newOnHand, newReserved);
        var newState = StockStateCalculator.Compute(itemLocation.Available, itemLocation.ReorderLevel);

        var movement = StockMovement.Create(
            itemLocation.ItemId,
            itemLocation.LocationId,
            request.Type,
            storedQuantity,
            request.UnitCost,
            request.OrderId,
            request.Reference,
            request.Reason,
            request.SupplierId,
            request.ApprovedBy,
            request.MovementDate,
            request.At);

        StockAlert? alert = newState != previousState
            ? new StockAlert(
                itemLocation.ItemId,
                request.ItemCode,
                itemLocation.LocationId,
                request.LocationCode,
                previousState,
                newState,
                itemLocation.Available,
                itemLocation.ReorderLevel)
            : null;

        return Result.Success(new StockPostResult(movement, alert));
    }
}
