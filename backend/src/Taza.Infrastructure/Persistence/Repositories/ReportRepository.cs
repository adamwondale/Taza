using Microsoft.EntityFrameworkCore;
using Taza.Application.Common.Interfaces;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Stock;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class ReportRepository(
    TazaDbContext db,
    IBillingRepository billing,
    IStockRepository stock) : IReportRepository
{
    public async Task<ManagerDashboardCounts> GetManagerDashboardCountsAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var orders = await db.Orders.AsNoTracking()
            .Select(o => new { o.Status, o.Deadline })
            .ToListAsync(cancellationToken);

        var countsByStatus = orders
            .GroupBy(o => o.Status)
            .ToDictionary(g => g.Key, g => g.Count());

        var overdueCount = orders.Count(o =>
            o.Deadline < today
            && o.Status != OrderStatus.DeliveredAndClosed
            && o.Status != OrderStatus.Cancelled);

        var awaitingDecision = orders.Count(o =>
            o.Status is OrderStatus.AwaitingDesignApproval or OrderStatus.AwaitingSampleApproval);

        var readyToAuthorize = orders.Count(o =>
            o.Status is OrderStatus.DesignApproved or OrderStatus.SampleApproved);

        var readyForDelivery = orders.Count(o => o.Status == OrderStatus.ReadyForDelivery);

        var stockBalances = await stock.ListBalancesAsync(null, null, null, cancellationToken);
        var stockAlerts = stockBalances.Count(b =>
            b.State is "low" or "out" or "shortage" || (b.ReorderLevel > 0 && b.Available <= b.ReorderLevel));

        var receivables = await billing.ListReceivablesAsync(today, cancellationToken);
        var receivablesTotal = receivables.Where(r => r.Balance > 0m).Sum(r => r.Balance);

        return new ManagerDashboardCounts(
            countsByStatus,
            overdueCount,
            awaitingDecision,
            readyToAuthorize,
            readyForDelivery,
            stockAlerts,
            receivablesTotal);
    }

    public async Task<FloorDashboardData> GetFloorDashboardAsync(
        int floor,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var activeTickets = await db.ProductionTickets.AsNoTracking()
            .Where(t => t.Floor == floor && t.Status != ProductionTicketStatus.Completed)
            .Join(
                db.Orders.AsNoTracking(),
                t => t.OrderId,
                o => o.Id,
                (t, o) => new { Ticket = t, Order = o })
            .OrderBy(x => x.Order.Deadline)
            .ThenBy(x => x.Order.OrderNo)
            .Select(x => new FloorTicketSummaryDto(
                x.Ticket.Id,
                x.Ticket.OrderId,
                x.Order.OrderNo,
                x.Order.Title,
                x.Ticket.Type.ToString(),
                x.Ticket.Status.ToString(),
                x.Order.Deadline,
                x.Ticket.TargetQty,
                x.Ticket.PauseReason))
            .ToListAsync(cancellationToken);

        var locationCode = floor == 6 ? Location.Store6F : Location.Store2F;
        var balances = await stock.ListBalancesAsync(locationCode, null, null, cancellationToken);
        var alerts = balances
            .Where(b => b.State is "low" or "out" or "shortage" || (b.ReorderLevel > 0 && b.Available <= b.ReorderLevel))
            .Select(b => new FloorStoreAlertDto(
                b.ItemId,
                b.ItemCode,
                b.ItemNameEn,
                b.ItemNameAm,
                b.LocationCode,
                b.Available,
                b.ReorderLevel,
                b.State))
            .ToList();

        var pausedCount = activeTickets.Count(t => string.Equals(t.Status, nameof(ProductionTicketStatus.Paused), StringComparison.OrdinalIgnoreCase));

        return new FloorDashboardData(
            floor,
            activeTickets.Count,
            activeTickets,
            pausedCount,
            alerts);
    }

    public async Task<DesignerDashboardData> GetDesignerDashboardAsync(
        Guid designerId,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var orders = await db.Orders.AsNoTracking()
            .Include(o => o.ApprovalLogs)
            .Where(o => o.AssignedDesignerId == designerId
                && o.Status != OrderStatus.DeliveredAndClosed
                && o.Status != OrderStatus.Cancelled)
            .OrderBy(o => o.Deadline)
            .ThenBy(o => o.OrderNo)
            .ToListAsync(cancellationToken);

        var clientIds = orders.Select(o => o.ClientId).Distinct().ToArray();
        var clientNames = await GetClientNamesAsync(clientIds, cancellationToken);

        var summaries = orders
            .Select(o =>
            {
                var latestNote = o.ApprovalLogs
                    .Where(a => a.Gate == ApprovalGate.Design && a.Decision == ClientDecision.ChangesRequested)
                    .OrderByDescending(a => a.At)
                    .Select(a => a.Notes)
                    .FirstOrDefault();

                return new DesignerQueueSummaryDto(
                    o.Id,
                    o.OrderNo,
                    o.Title,
                    clientNames.TryGetValue(o.ClientId, out var c) ? c : string.Empty,
                    o.Deadline,
                    o.Priority.ToString(),
                    o.DesignRevisions,
                    latestNote);
            })
            .ToList();

        var revisionRequests = summaries
            .Where(s => s.DesignRevisions > 0 || !string.IsNullOrWhiteSpace(s.LatestRevisionNotes))
            .ToList();

        return new DesignerDashboardData(
            summaries.Count,
            revisionRequests.Count,
            summaries,
            revisionRequests);
    }

    public async Task<IReadOnlyList<Order>> ListOrdersForReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var query = db.Orders.AsNoTracking();
        if (from is { } f)
        {
            var fromAt = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3));
            query = query.Where(o => o.CreatedAt >= fromAt);
        }

        if (to is { } t)
        {
            var toAt = new DateTimeOffset(t.ToDateTime(TimeOnly.MaxValue), TimeSpan.FromHours(3));
            query = query.Where(o => o.CreatedAt <= toAt);
        }

        return await query.OrderBy(o => o.OrderNo).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> ListOrdersWithHistoryAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var query = db.Orders.AsNoTracking().Include(o => o.History.OrderBy(h => h.At)).AsQueryable();
        if (from is { } f)
        {
            var fromAt = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3));
            query = query.Where(o => o.CreatedAt >= fromAt);
        }

        if (to is { } t)
        {
            var toAt = new DateTimeOffset(t.ToDateTime(TimeOnly.MaxValue), TimeSpan.FromHours(3));
            query = query.Where(o => o.CreatedAt <= toAt);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<StockBalanceDto>> ListStockBalancesForReportAsync(
        string? locationCode,
        CancellationToken cancellationToken = default) =>
        stock.ListBalancesAsync(locationCode, null, null, cancellationToken);

    public Task<IReadOnlyList<StockMovementDto>> ListStockMovementsForReportAsync(
        string? locationCode,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        var fromDate = from is { } f ? DateOnly.FromDateTime(f.ToOffset(TimeSpan.FromHours(3)).DateTime) : (DateOnly?)null;
        var toDate = to is { } t ? DateOnly.FromDateTime(t.ToOffset(TimeSpan.FromHours(3)).DateTime) : (DateOnly?)null;
        return stock.ListMovementsAsync(null, locationCode, fromDate, toDate, cancellationToken);
    }

    public async Task<IReadOnlyList<DamageReportRowDto>> ListDamageForReportAsync(
        string? locationCode,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        var query = from d in db.DamageRequests.AsNoTracking()
                    join i in db.Items.AsNoTracking() on d.ItemId equals i.Id
                    join l in db.Locations.AsNoTracking() on d.LocationId equals l.Id
                    select new { d, i, l };

        if (!string.IsNullOrWhiteSpace(locationCode))
        {
            query = query.Where(x => x.l.Code == locationCode);
        }

        if (from is { } f)
        {
            query = query.Where(x => x.d.RequestedAt >= f);
        }

        if (to is { } t)
        {
            query = query.Where(x => x.d.RequestedAt <= t);
        }

        return await query
            .OrderByDescending(x => x.d.RequestedAt)
            .Select(x => new DamageReportRowDto(
                x.d.Id,
                x.i.Code,
                x.i.NameEn,
                x.i.NameAm,
                x.l.Code,
                x.d.Quantity,
                x.d.Reason,
                x.d.Status.ToString(),
                x.d.RequestedAt,
                x.d.DecidedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MaterialUsageReportRowDto>> ListMaterialUsageForReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var query = from r in db.MaterialRequirements.AsNoTracking()
                    join o in db.Orders.AsNoTracking() on r.OrderId equals o.Id
                    join i in db.Items.AsNoTracking() on r.ItemId equals i.Id
                    where r.Source == MaterialSource.Taza
                    select new { r, o, i };

        if (from is { } f)
        {
            var fromAt = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3));
            query = query.Where(x => x.o.CreatedAt >= fromAt);
        }

        if (to is { } t)
        {
            var toAt = new DateTimeOffset(t.ToDateTime(TimeOnly.MaxValue), TimeSpan.FromHours(3));
            query = query.Where(x => x.o.CreatedAt <= toAt);
        }

        return await query
            .OrderBy(x => x.o.OrderNo)
            .ThenBy(x => x.i.Code)
            .Select(x => new MaterialUsageReportRowDto(
                x.o.Id,
                x.o.OrderNo,
                x.i.Id,
                x.i.Code,
                x.i.NameEn,
                x.r.Unit,
                x.r.Quantity,
                x.r.IssuedQty,
                x.r.ReturnedQty))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentReportRowDto>> ListPaymentsForReportAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        var query = from p in db.Payments.AsNoTracking()
                    join o in db.Orders.AsNoTracking() on p.OrderId equals o.Id
                    select new { p, o };

        if (from is { } f)
        {
            query = query.Where(x => x.p.CreatedAt >= f);
        }

        if (to is { } t)
        {
            query = query.Where(x => x.p.CreatedAt <= t);
        }

        return await query
            .OrderByDescending(x => x.p.CreatedAt)
            .Select(x => new PaymentReportRowDto(
                x.p.Id,
                x.o.Id,
                x.o.OrderNo,
                x.p.Method,
                x.p.Amount,
                x.p.ReversalOfPaymentId != null,
                x.p.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReceivableAgeingSource>> ListReceivablesForAgeingAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var records = await billing.ListReceivablesAsync(today, cancellationToken);
        return records
            .Where(r => r.Balance > 0m)
            .Select(r => new ReceivableAgeingSource(
                r.OrderId,
                r.OrderNo,
                r.ClientId,
                r.ClientName,
                r.DueDate,
                r.Balance))
            .ToList();
    }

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
            .Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }
}
