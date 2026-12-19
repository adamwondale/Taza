namespace Taza.Domain.Inventory;

public sealed record StockAlert(
    Guid ItemId,
    string ItemCode,
    Guid LocationId,
    string LocationCode,
    StockState PreviousState,
    StockState NewState,
    decimal Available,
    decimal ReorderLevel);

public static class StockStateCalculator
{
    public static StockState Compute(decimal available, decimal reorderLevel)
    {
        if (available <= 0m)
        {
            return StockState.Out;
        }

        if (available <= reorderLevel)
        {
            return StockState.Low;
        }

        return StockState.Ok;
    }
}
