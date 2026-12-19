using Taza.Domain.Common;

namespace Taza.Domain.Inventory;

public sealed class StockCount
{
    private StockCount()
    {
    }

    public Guid Id { get; private set; }

    public Guid LocationId { get; private set; }

    public Guid CountedBy { get; private set; }

    public DateTimeOffset At { get; private set; }

    public List<StockCountLine> Lines { get; private set; } = [];

    public static StockCount Create(Guid locationId, Guid countedBy, DateTimeOffset at) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            LocationId = locationId,
            CountedBy = countedBy,
            At = at,
        };

    public Result<StockPostResult?> AddLine(
        ItemLocation itemLocation,
        string itemCode,
        string locationCode,
        decimal countedQty,
        string? reason)
    {
        var systemQty = itemLocation.OnHand;
        var variance = countedQty - systemQty;

        if (variance == 0m)
        {
            Lines.Add(StockCountLine.Create(
                Id,
                itemLocation.ItemId,
                systemQty,
                countedQty,
                reason,
                adjustmentMovementId: null));
            return Result.Success<StockPostResult?>(null);
        }

        var postResult = StockLedger.Post(
            itemLocation,
            new StockPostRequest(
                ItemCode: itemCode,
                LocationCode: locationCode,
                Type: StockMovementType.Adjustment,
                Quantity: variance,
                At: At,
                Reference: $"CNT-{Id:N}",
                Reason: reason,
                ApprovedBy: CountedBy,
                MovementDate: DateOnly.FromDateTime(At.UtcDateTime)));

        if (!postResult.IsSuccess)
        {
            return Result.Failure<StockPostResult?>(postResult.Error!);
        }

        Lines.Add(StockCountLine.Create(
            Id,
            itemLocation.ItemId,
            systemQty,
            countedQty,
            reason,
            adjustmentMovementId: postResult.Value.Movement.Id));

        return Result.Success<StockPostResult?>(postResult.Value);
    }
}
