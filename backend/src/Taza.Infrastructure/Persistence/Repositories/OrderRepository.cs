using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Orders;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class OrderRepository(TazaDbContext db) : IOrderRepository
{
    public async Task<Order?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.Orders
            .Include(x => x.Lines.OrderBy(l => l.LineNo))
            .Include(x => x.History.OrderBy(h => h.At))
            .Include(x => x.Proofs.OrderBy(p => p.Version))
            .Include(x => x.ApprovalLogs.OrderBy(a => a.At))
            .Include(x => x.Deliveries.OrderBy(d => d.DeliveredAt))
                .ThenInclude(d => d.Lines)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Order?> LockByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var locked = await db.Orders
            .FromSqlInterpolated($"SELECT * FROM orders WHERE id = {id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

        return locked is null
            ? null
            : await FindByIdAsync(id, cancellationToken);
    }

    public async Task<(IReadOnlyList<Order> Items, int Total)> ListAsync(
        OrderStatus? status,
        OrderCategory? category,
        Guid? clientId,
        bool? overdue,
        string? query,
        DateOnly today,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var orders = db.Orders.AsNoTracking();

        if (status is { } filterStatus)
        {
            orders = orders.Where(x => x.Status == filterStatus);
        }

        if (category is { } filterCategory)
        {
            orders = orders.Where(x => x.Category == filterCategory);
        }

        if (clientId is { } filterClientId)
        {
            orders = orders.Where(x => x.ClientId == filterClientId);
        }

        if (overdue is { } isOverdue)
        {
            orders = isOverdue
                ? orders.Where(x =>
                    x.Deadline < today
                    && x.Status != OrderStatus.DeliveredAndClosed
                    && x.Status != OrderStatus.Cancelled)
                : orders.Where(x =>
                    x.Deadline >= today
                    || x.Status == OrderStatus.DeliveredAndClosed
                    || x.Status == OrderStatus.Cancelled);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var escaped = query.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";

            orders = orders.Where(x =>
                EF.Functions.ILike(x.OrderNo, pattern, "\\")
                || EF.Functions.ILike(x.Title, pattern, "\\")
                || db.Clients.Any(c => c.Id == x.ClientId && EF.Functions.ILike(c.Name, pattern, "\\")));
        }

        var total = await orders.CountAsync(cancellationToken);
        var items = await orders
            .OrderBy(x => x.Deadline)
            .ThenBy(x => x.OrderNo)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken = default) =>
        await db.Orders.AddAsync(order, cancellationToken);

    public async Task<bool> ExistsClientAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        await db.Clients.AsNoTracking().AnyAsync(x => x.Id == clientId, cancellationToken);

    public async Task<string?> GetClientNameAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        await db.Clients.AsNoTracking()
            .Where(x => x.Id == clientId)
            .Select(x => x.Name)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetClientNamesAsync(
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default)
    {
        if (clientIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var ids = clientIds.Distinct().ToArray();
        return await db.Clients.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var ids = userIds.Distinct().ToArray();
        return await db.Users.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(
                x => x.Id,
                x => string.IsNullOrWhiteSpace(x.Name) ? (x.UserName ?? x.Id.ToString()) : x.Name,
                cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> FindDesignQueueAsync(
        string assigneeFilter,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var query = db.Orders
            .AsNoTracking()
            .Include(x => x.ApprovalLogs.OrderBy(a => a.At))
            .Where(x => x.Status == OrderStatus.DesignInProgress);

        query = assigneeFilter switch
        {
            "me" => query.Where(x => x.AssignedDesignerId == currentUserId),
            "unassigned" => query.Where(x => x.AssignedDesignerId == null),
            _ => query,
        };

        return await query
            .OrderBy(x => x.Deadline)
            .ThenBy(x => x.OrderNo)
            .ToListAsync(cancellationToken);
    }
}
