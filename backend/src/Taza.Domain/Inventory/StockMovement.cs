namespace Taza.Domain.Inventory;

public sealed class StockMovement
{
    private StockMovement()
    {
    }

    public Guid Id { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid LocationId { get; private set; }

    public StockMovementType Type { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal? UnitCost { get; private set; }

    public Guid? OrderId { get; private set; }

    public string? Reference { get; private set; }

    public string? Reason { get; private set; }

    public Guid? SupplierId { get; private set; }

    public Guid? ApprovedBy { get; private set; }

    public DateOnly? MovementDate { get; private set; }

    public DateTimeOffset At { get; private set; }

    internal static StockMovement Create(
        Guid itemId,
        Guid locationId,
        StockMovementType type,
        decimal quantity,
        decimal? unitCost,
        Guid? orderId,
        string? reference,
        string? reason,
        Guid? supplierId,
        Guid? approvedBy,
        DateOnly? movementDate,
        DateTimeOffset at) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            ItemId = itemId,
            LocationId = locationId,
            Type = type,
            Quantity = quantity,
            UnitCost = unitCost,
            OrderId = orderId,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            SupplierId = supplierId,
            ApprovedBy = approvedBy,
            MovementDate = movementDate,
            At = at,
        };
}
