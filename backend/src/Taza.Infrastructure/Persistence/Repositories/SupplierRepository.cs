using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Suppliers;
using Taza.Domain.Inventory;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class SupplierRepository(TazaDbContext db) : ISupplierRepository
{
    public async Task<(IReadOnlyList<Supplier> Items, int Total)> ListAsync(
        string? query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var suppliers = db.Suppliers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var escaped = query.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";
            suppliers = suppliers.Where(x =>
                EF.Functions.ILike(x.Name, pattern, "\\")
                || (x.Phone != null && EF.Functions.ILike(x.Phone, pattern, "\\")));
        }

        var total = await suppliers.CountAsync(cancellationToken);
        var items = await suppliers
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task AddAsync(Supplier supplier, CancellationToken cancellationToken = default) =>
        await db.Suppliers.AddAsync(supplier, cancellationToken);
}
