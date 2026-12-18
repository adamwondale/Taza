using Taza.Domain.Common;

namespace Taza.Domain.Inventory;

public sealed class Item
{
    private Item()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string NameAm { get; private set; } = string.Empty;

    public string Category { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    public decimal StandardCost { get; private set; }

    public bool Active { get; private set; } = true;

    public List<ItemLocation> Locations { get; private set; } = [];

    public static Result<Item> Create(
        string code,
        string nameEn,
        string nameAm,
        string category,
        string unit,
        decimal standardCost,
        bool active = true)
    {
        var item = new Item
        {
            Id = Guid.CreateVersion7(),
        };

        var apply = item.Apply(code, nameEn, nameAm, category, unit, standardCost, active);
        return apply.IsSuccess ? Result.Success(item) : Result.Failure<Item>(apply.Error!);
    }

    public Result Update(
        string code,
        string nameEn,
        string nameAm,
        string category,
        string unit,
        decimal standardCost,
        bool active) =>
        Apply(code, nameEn, nameAm, category, unit, standardCost, active);

    public Result SetReorderLevel(Guid locationId, decimal reorderLevel)
    {
        if (reorderLevel < 0m)
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "Reorder level cannot be negative."));
        }

        var existing = Locations.FirstOrDefault(x => x.LocationId == locationId);
        if (existing is null)
        {
            Locations.Add(ItemLocation.Create(Id, locationId, reorderLevel));
        }
        else
        {
            existing.SetReorderLevel(reorderLevel);
        }

        return Result.Success();
    }

    private Result Apply(
        string code,
        string nameEn,
        string nameAm,
        string category,
        string unit,
        decimal standardCost,
        bool active)
    {
        if (string.IsNullOrWhiteSpace(code)
            || string.IsNullOrWhiteSpace(nameEn)
            || string.IsNullOrWhiteSpace(nameAm)
            || string.IsNullOrWhiteSpace(category)
            || string.IsNullOrWhiteSpace(unit))
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "Item details are required."));
        }

        if (standardCost < 0m)
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "Standard cost cannot be negative."));
        }

        Code = code.Trim().ToUpperInvariant();
        NameEn = nameEn.Trim();
        NameAm = nameAm.Trim();
        Category = category.Trim();
        Unit = unit.Trim();
        StandardCost = standardCost;
        Active = active;
        return Result.Success();
    }
}
