namespace Taza.Domain.Inventory;

public sealed class StockCountLine
{
    private StockCountLine()
    {
    }

    public Guid Id { get; private set; }

    public Guid StockCountId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal SystemQty { get; private set; }

    public decimal CountedQty { get; private set; }

    public decimal Variance { get; private set; }

    public string? Reason { get; private set; }

    public Guid? AdjustmentMovementId { get; private set; }

    internal static StockCountLine Create(
        Guid stockCountId,
        Guid itemId,
        decimal systemQty,
        decimal countedQty,
        string? reason,
        Guid? adjustmentMovementId) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            StockCountId = stockCountId,
            ItemId = itemId,
            SystemQty = systemQty,
            CountedQty = countedQty,
            Variance = countedQty - systemQty,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            AdjustmentMovementId = adjustmentMovementId,
        };
}
