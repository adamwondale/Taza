using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Billing;
using Taza.Domain.Billing;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class BillingRepository(TazaDbContext db) : IBillingRepository
{
    public async Task<IReadOnlyList<Invoice>> GetInvoicesByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        await db.Invoices
            .AsNoTracking()
            .Where(i => i.OrderId == orderId)
            .OrderBy(i => i.CreatedAt)
            .ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Payment>> GetPaymentsByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        await db.Payments
            .Include(p => p.ChequeEvents)
            .Where(p => p.OrderId == orderId)
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

    public Task<Payment?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default) =>
        db.Payments
            .Include(p => p.ChequeEvents)
            .SingleOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

    public Task<CreditAuthorization?> GetCreditByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        db.CreditAuthorizations
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.OrderId == orderId, cancellationToken);

    public Task<RefundDecision?> GetRefundDecisionByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        db.RefundDecisions
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.OrderId == orderId, cancellationToken);

    public async Task<decimal> GetPaidAmountByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var payments = await db.Payments
            .AsNoTracking()
            .Include(p => p.ChequeEvents)
            .Where(p => p.OrderId == orderId)
            .ToListAsync(cancellationToken);

        return payments
            .Where(PaymentRules.IsCountedPaid)
            .Sum(p => p.Amount);
    }

    public async Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default) =>
        await db.Invoices.AddAsync(invoice, cancellationToken);

    public async Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default) =>
        await db.Payments.AddAsync(payment, cancellationToken);

    public async Task AddChequeEventAsync(ChequeEvent chequeEvent, CancellationToken cancellationToken = default) =>
        await db.ChequeEvents.AddAsync(chequeEvent, cancellationToken);

    public async Task AddCreditAsync(CreditAuthorization credit, CancellationToken cancellationToken = default) =>
        await db.CreditAuthorizations.AddAsync(credit, cancellationToken);

    public async Task AddRefundDecisionAsync(RefundDecision decision, CancellationToken cancellationToken = default) =>
        await db.RefundDecisions.AddAsync(decision, cancellationToken);

    public async Task<decimal> GetClientCreditExposureAsync(
        Guid clientId,
        Guid? excludeOrderId = null,
        CancellationToken cancellationToken = default)
    {
        var ordersQuery = db.Orders
            .AsNoTracking()
            .Where(o => o.ClientId == clientId
                && (o.PaymentStatus == PaymentStatus.CreditAuthorized
                    || o.PaymentStatus == PaymentStatus.Overdue));

        if (excludeOrderId is { } excluded)
        {
            ordersQuery = ordersQuery.Where(o => o.Id != excluded);
        }

        var orders = await ordersQuery
            .Select(o => new { o.Id, o.TotalAmount })
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
        {
            return 0m;
        }

        var orderIds = orders.Select(o => o.Id).ToList();
        var payments = await db.Payments
            .AsNoTracking()
            .Include(p => p.ChequeEvents)
            .Where(p => orderIds.Contains(p.OrderId))
            .ToListAsync(cancellationToken);

        var paidByOrder = payments
            .Where(PaymentRules.IsCountedPaid)
            .GroupBy(p => p.OrderId)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        var exposure = 0m;
        foreach (var order in orders)
        {
            var paid = paidByOrder.GetValueOrDefault(order.Id, 0m);
            exposure += Math.Max(0m, order.TotalAmount - paid);
        }

        return exposure;
    }

    public async Task<ClientBalanceSummary> GetClientBalanceSummaryAsync(
        Guid clientId,
        CancellationToken cancellationToken = default)
    {
        var orders = await db.Orders
            .AsNoTracking()
            .Where(o => o.ClientId == clientId)
            .Select(o => new { o.Id, o.TotalAmount, o.PaymentStatus })
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
        {
            return new ClientBalanceSummary(0m, 0m, 0m, 0m);
        }

        var orderIds = orders.Select(o => o.Id).ToList();
        var totalBilled = await db.Invoices
            .AsNoTracking()
            .Where(i => orderIds.Contains(i.OrderId))
            .SumAsync(i => (decimal?)i.Amount, cancellationToken) ?? 0m;

        var payments = await db.Payments
            .AsNoTracking()
            .Include(p => p.ChequeEvents)
            .Where(p => orderIds.Contains(p.OrderId))
            .ToListAsync(cancellationToken);

        var paidByOrder = payments
            .Where(PaymentRules.IsCountedPaid)
            .GroupBy(p => p.OrderId)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        var totalPaid = paidByOrder.Values.Sum();
        var creditExposure = 0m;
        foreach (var order in orders.Where(o =>
                     o.PaymentStatus is PaymentStatus.CreditAuthorized or PaymentStatus.Overdue))
        {
            var paid = paidByOrder.GetValueOrDefault(order.Id, 0m);
            creditExposure += Math.Max(0m, order.TotalAmount - paid);
        }

        return new ClientBalanceSummary(
            totalBilled,
            totalPaid,
            totalBilled - totalPaid,
            creditExposure);
    }

    public async Task<IReadOnlyList<ReceivableRecord>> ListReceivablesAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var credits = await db.CreditAuthorizations
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (credits.Count == 0)
        {
            return [];
        }

        var orderIds = credits.Select(c => c.OrderId).Distinct().ToList();
        var orders = await db.Orders
            .AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.OrderNo, o.ClientId, o.Status, o.TotalAmount })
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        var clientIds = orders.Values.Select(o => o.ClientId).Distinct().ToList();
        var clientNames = await db.Clients
            .AsNoTracking()
            .Where(c => clientIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var payments = await db.Payments
            .AsNoTracking()
            .Include(p => p.ChequeEvents)
            .Where(p => orderIds.Contains(p.OrderId))
            .ToListAsync(cancellationToken);
        var paymentsByOrder = payments
            .GroupBy(p => p.OrderId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Payment>)g.ToList());

        var refundsByOrder = await db.RefundDecisions
            .AsNoTracking()
            .Where(r => orderIds.Contains(r.OrderId))
            .ToDictionaryAsync(r => r.OrderId, cancellationToken);

        var records = new List<ReceivableRecord>();
        foreach (var credit in credits)
        {
            if (!orders.TryGetValue(credit.OrderId, out var order))
            {
                continue;
            }

            var orderPayments = paymentsByOrder.GetValueOrDefault(order.Id, []);
            var refund = refundsByOrder.GetValueOrDefault(order.Id);
            var summary = PaymentRules.Calculate(
                order.TotalAmount,
                order.Status,
                orderPayments,
                credit,
                refund,
                today);

            if (summary.Balance <= 0m)
            {
                continue;
            }

            var isOverdue = credit.DueDate < today;
            records.Add(new ReceivableRecord(
                order.Id,
                order.OrderNo,
                order.ClientId,
                clientNames.GetValueOrDefault(order.ClientId, string.Empty),
                order.Status,
                isOverdue ? PaymentStatus.Overdue : summary.Status,
                credit.Amount,
                summary.Balance,
                credit.DueDate,
                isOverdue));
        }

        return records
            .OrderBy(r => r.DueDate)
            .ThenBy(r => r.OrderNo, StringComparer.Ordinal)
            .ToList();
    }
}
