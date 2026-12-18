using Taza.Application.Common.Auth;
using Taza.Domain.Inventory;

namespace Taza.Application.Features.Items;

public sealed record LocationDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAm,
    int Floor)
{
    public static LocationDto From(Location location) => new(
        location.Id,
        location.Code,
        location.NameEn,
        location.NameAm,
        location.Floor);
}

public sealed record ItemLocationDto(
    Guid LocationId,
    string LocationCode,
    string LocationNameEn,
    string LocationNameAm,
    int Floor,
    decimal ReorderLevel,
    decimal OnHand,
    decimal Reserved)
{
    public static ItemLocationDto From(ItemLocation itemLocation) => new(
        itemLocation.LocationId,
        itemLocation.Location?.Code ?? string.Empty,
        itemLocation.Location?.NameEn ?? string.Empty,
        itemLocation.Location?.NameAm ?? string.Empty,
        itemLocation.Location?.Floor ?? 0,
        itemLocation.ReorderLevel,
        itemLocation.OnHand,
        itemLocation.Reserved);
}

public sealed record ItemDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAm,
    string Category,
    string Unit,
    [property: PriceField] decimal StandardCost,
    bool Active,
    IReadOnlyList<ItemLocationDto> Locations)
{
    public static ItemDto From(Item item) => new(
        item.Id,
        item.Code,
        item.NameEn,
        item.NameAm,
        item.Category,
        item.Unit,
        item.StandardCost,
        item.Active,
        item.Locations
            .OrderBy(l => l.Location?.Floor ?? 0)
            .ThenBy(l => l.Location?.Code ?? string.Empty, StringComparer.Ordinal)
            .Select(ItemLocationDto.From)
            .ToList());
}
