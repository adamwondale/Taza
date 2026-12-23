using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Orders;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class OrderLinkRepository(TazaDbContext db) : IOrderLinkRepository
{
    public Task<bool> ExistsAsync(Guid orderId, Guid linkedOrderId, CancellationToken cancellationToken = default) =>
        db.OrderLinks.AsNoTracking()
            .AnyAsync(x => x.OrderId == orderId && x.LinkedOrderId == linkedOrderId, cancellationToken);

    public async Task AddAsync(OrderLink link, CancellationToken cancellationToken = default) =>
        await db.OrderLinks.AddAsync(link, cancellationToken);

    public async Task<IReadOnlyList<LinkedOrderSummaryDto>> GetLinkedOrdersAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var links = await db.OrderLinks.AsNoTracking()
            .Where(x => x.OrderId == orderId || x.LinkedOrderId == orderId)
            .ToListAsync(cancellationToken);

        if (links.Count == 0)
        {
            return [];
        }

        var otherIds = links
            .Select(x => x.GetOtherOrderId(orderId))
            .Distinct()
            .ToArray();

        return await db.Orders.AsNoTracking()
            .Where(o => otherIds.Contains(o.Id))
            .OrderBy(o => o.OrderNo)
            .Select(o => new LinkedOrderSummaryDto(
                o.Id,
                o.OrderNo,
                o.Title,
                o.Category,
                o.Status))
            .ToListAsync(cancellationToken);
    }
}
