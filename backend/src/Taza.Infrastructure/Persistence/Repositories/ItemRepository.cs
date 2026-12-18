using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Items;
using Taza.Domain.Inventory;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class ItemRepository(TazaDbContext db) : IItemRepository
{
    public async Task<Item?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.Items
            .Include(x => x.Locations)
            .ThenInclude(x => x.Location)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<bool> ExistsByCodeAsync(
        string normalizedCode,
        Guid? excludeItemId = null,
        CancellationToken cancellationToken = default) =>
        await db.Items.AsNoTracking().AnyAsync(
            x => x.Code == normalizedCode && (excludeItemId == null || x.Id != excludeItemId.Value),
            cancellationToken);

    public async Task<(IReadOnlyList<Item> Items, int Total)> ListAsync(
        string? query,
        string? category,
        bool? active,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var items = db.Items
            .AsNoTracking()
            .Include(x => x.Locations)
            .ThenInclude(x => x.Location)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var escaped = query.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";
            items = items.Where(x =>
                EF.Functions.ILike(x.Code, pattern, "\\")
                || EF.Functions.ILike(x.NameEn, pattern, "\\")
                || EF.Functions.ILike(x.NameAm, pattern, "\\"));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var trimmedCategory = category.Trim();
            items = items.Where(x => x.Category == trimmedCategory);
        }

        if (active is { } isActive)
        {
            items = items.Where(x => x.Active == isActive);
        }

        var total = await items.CountAsync(cancellationToken);
        var list = await items
            .OrderBy(x => x.Code)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (list, total);
    }

    public async Task AddAsync(Item item, CancellationToken cancellationToken = default) =>
        await db.Items.AddAsync(item, cancellationToken);

    public async Task<IReadOnlyDictionary<string, Location>> GetLocationsByCodeAsync(
        CancellationToken cancellationToken = default)
    {
        var locations = await db.Locations.AsNoTracking().ToListAsync(cancellationToken);
        return locations.ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<Location>> ListLocationsAsync(CancellationToken cancellationToken = default) =>
        await db.Locations.AsNoTracking().OrderBy(x => x.Floor).ThenBy(x => x.Code).ToListAsync(cancellationToken);
}
