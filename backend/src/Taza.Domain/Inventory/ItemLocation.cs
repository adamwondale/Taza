namespace Taza.Domain.Inventory;

public sealed class ItemLocation
{
    private ItemLocation()
    {
    }

    public Guid Id { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid LocationId { get; private set; }

    public Location? Location { get; private set; }

    public decimal ReorderLevel { get; private set; }

    public decimal OnHand { get; private set; }

    public decimal Reserved { get; private set; }

    public decimal Available => OnHand - Reserved;

    internal static ItemLocation Create(Guid itemId, Guid locationId, decimal reorderLevel) => new()
    {
        Id = Guid.CreateVersion7(),
        ItemId = itemId,
        LocationId = locationId,
        ReorderLevel = reorderLevel,
        OnHand = 0m,
        Reserved = 0m,
    };

    internal void SetReorderLevel(decimal reorderLevel) => ReorderLevel = reorderLevel;

    internal void ApplyBalances(decimal onHand, decimal reserved)
    {
        OnHand = onHand;
        Reserved = reserved;
    }
}
