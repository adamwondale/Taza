namespace Taza.Application.Features.Items;

public sealed record ItemLocationInput(string LocationCode, decimal ReorderLevel);

public sealed record CreateItemCommand(
    string Code,
    string NameEn,
    string NameAm,
    string Category,
    string Unit,
    decimal StandardCost = 0m,
    bool Active = true,
    IReadOnlyList<ItemLocationInput>? Locations = null);

public sealed record UpdateItemCommand(
    Guid Id,
    string Code,
    string NameEn,
    string NameAm,
    string Category,
    string Unit,
    decimal StandardCost,
    bool Active);

public sealed record SetItemLocationsCommand(
    Guid ItemId,
    IReadOnlyList<ItemLocationInput> Locations);

public sealed record ListItemsQuery(
    string? Query = null,
    string? Category = null,
    bool? Active = null,
    int Page = 1,
    int PageSize = 20);

public sealed record GetItemQuery(Guid Id);
