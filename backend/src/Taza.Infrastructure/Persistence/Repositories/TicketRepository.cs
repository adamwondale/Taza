using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Tickets;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class TicketRepository(TazaDbContext db) : ITicketRepository
{
    public async Task<ProductionTicket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.ProductionTickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProductionTicket>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        await db.ProductionTickets
            .Where(t => t.OrderId == orderId)
            .OrderBy(t => t.Revision)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProductionTicket>> ListAsync(
        int? floor,
        ProductionTicketStatus? status,
        CancellationToken cancellationToken = default)
    {
        var query = db.ProductionTickets.AsQueryable();

        if (floor is { } f)
        {
            query = query.Where(t => t.Floor == f);
        }

        if (status is { } s)
        {
            query = query.Where(t => t.Status == s);
        }
        else
        {
            query = query.Where(t => t.Status != ProductionTicketStatus.Closed);
        }

        return await query
            .OrderBy(t => t.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(ProductionTicket ticket, CancellationToken cancellationToken = default) =>
        await db.ProductionTickets.AddAsync(ticket, cancellationToken);

    public async Task AddRangeAsync(IEnumerable<ProductionTicket> tickets, CancellationToken cancellationToken = default) =>
        await db.ProductionTickets.AddRangeAsync(tickets, cancellationToken);

    public async Task AddOutputAsync(ProductionOutput output, CancellationToken cancellationToken = default) =>
        await db.ProductionOutputs.AddAsync(output, cancellationToken);

    public async Task<IReadOnlyList<ProductionOutput>> GetOutputsByTicketIdsAsync(
        IReadOnlyCollection<Guid> ticketIds,
        CancellationToken cancellationToken = default)
    {
        if (ticketIds.Count == 0)
        {
            return [];
        }

        var ids = ticketIds.Distinct().ToArray();
        return await db.ProductionOutputs
            .Where(o => ids.Contains(o.TicketId))
            .OrderByDescending(o => o.Date)
            .ThenByDescending(o => o.CreatedAt)
            .ToListAsync(cancellationToken);
    }
}
