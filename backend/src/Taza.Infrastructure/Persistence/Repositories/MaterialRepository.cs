using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Materials;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class MaterialRepository(TazaDbContext db) : IMaterialRepository
{
    public async Task<IReadOnlyList<MaterialRequirement>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        await db.MaterialRequirements
            .Include(m => m.Receipts)
            .Where(m => m.OrderId == orderId)
            .OrderBy(m => m.Id)
            .ToListAsync(cancellationToken);

    public async Task AddRangeAsync(
        IEnumerable<MaterialRequirement> requirements,
        CancellationToken cancellationToken = default) =>
        await db.MaterialRequirements.AddRangeAsync(requirements, cancellationToken);

    public void RemoveRange(IEnumerable<MaterialRequirement> requirements) =>
        db.MaterialRequirements.RemoveRange(requirements);

    public async Task AddReceiptAsync(
        ClientMaterialReceipt receipt,
        CancellationToken cancellationToken = default) =>
        await db.ClientMaterialReceipts.AddAsync(receipt, cancellationToken);

    public async Task<IReadOnlyList<ShortageOrderEntry>> GetShortageOrdersNeedingItemAsync(
        Guid itemId,
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        var orders = await db.Orders
            .Include(o => o.Lines)
            .Where(o => o.MaterialStatus == MaterialStatus.Shortage
                && db.MaterialRequirements.Any(m =>
                    m.OrderId == o.Id
                    && m.Source == MaterialSource.Taza
                    && m.ItemId == itemId
                    && m.LocationId == locationId
                    && m.ReservedQty < m.Quantity))
            .OrderBy(o => o.Deadline)
            .ThenBy(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
        {
            return [];
        }

        var orderIds = orders.Select(o => o.Id).ToList();
        var allLines = await db.MaterialRequirements
            .Include(m => m.Receipts)
            .Where(m => orderIds.Contains(m.OrderId))
            .OrderBy(m => m.Id)
            .ToListAsync(cancellationToken);

        var linesByOrder = allLines
            .GroupBy(m => m.OrderId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<MaterialRequirement>)g.ToList());

        return orders
            .Select(o => new ShortageOrderEntry(
                o,
                linesByOrder.TryGetValue(o.Id, out var lines) ? lines : []))
            .ToList();
    }
}
