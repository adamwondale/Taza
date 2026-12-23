using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Notifications;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class NotificationOutboxRepository(
    TazaDbContext db,
    IBillingRepository billing)
    : INotificationOutboxRepository, INotificationDirectory, INotificationReminderSource, ITelegramLinkTokenRepository
{
    public async Task AddRangeAsync(
        IEnumerable<NotificationOutbox> entries,
        CancellationToken cancellationToken = default) =>
        await db.NotificationOutbox.AddRangeAsync(entries, cancellationToken);

    public async Task<IReadOnlyList<NotificationOutbox>> ListDueAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken = default) =>
        await db.NotificationOutbox
            .Where(x => x.Status == OutboxStatus.Pending && x.NextAttemptAt <= now)
            .OrderBy(x => x.NextAttemptAt)
            .ThenBy(x => x.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public Task<bool> ExistsByDedupeKeyAsync(string dedupeKey, CancellationToken cancellationToken = default) =>
        db.NotificationOutbox.AnyAsync(x => x.DedupeKey == dedupeKey, cancellationToken);

    public async Task<IReadOnlyList<NotificationOutbox>> ListAllForTestingAsync(
        string? channel = null,
        Guid? userId = null,
        string? eventType = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.NotificationOutbox.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(channel))
        {
            var normalizedChannel = channel.Trim().ToLowerInvariant();
            query = query.Where(x => x.Channel == normalizedChannel);
        }

        if (userId is { } uid)
        {
            query = query.Where(x => x.UserId == uid);
        }

        if (!string.IsNullOrWhiteSpace(eventType))
        {
            var normalizedEvent = NotificationTypes.NormalizeType(eventType);
            query = query.Where(x => x.EventType == normalizedEvent);
        }

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationUserInfo>> ListUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await db.Users
            .AsNoTracking()
            .Select(u => new
            {
                u.Id,
                u.Role,
                u.Floor,
                u.IsActive,
                u.Language,
                u.TelegramChatId,
                u.NotificationMutedTypes,
            })
            .ToListAsync(cancellationToken);

        return users
            .Select(u => new NotificationUserInfo(
                u.Id,
                u.Role,
                u.Floor,
                u.IsActive,
                u.Language,
                u.TelegramChatId,
                u.NotificationMutedTypes ?? []))
            .ToList();
    }

    public async Task<IReadOnlyList<DeadlineReminderCandidate>> ListOpenOrdersForDeadlineAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var twoDaysAhead = today.AddDays(2);
        return await db.Orders
            .AsNoTracking()
            .Where(o => o.Status != OrderStatus.DeliveredAndClosed
                && o.Status != OrderStatus.Cancelled
                && (o.Deadline == twoDaysAhead || o.Deadline < today))
            .Select(o => new DeadlineReminderCandidate(o.Id, o.OrderNo, o.Deadline, o.AssignedDesignerId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PendingDecisionCandidate>> ListPendingClientDecisionsAsync(
        DateTimeOffset thresholdUtc,
        CancellationToken cancellationToken = default)
    {
        var shareLogs = await db.ApprovalLogs
            .AsNoTracking()
            .Where(a => a.SharedAt != null && a.SharedAt <= thresholdUtc)
            .OrderByDescending(a => a.SharedAt)
            .Select(a => new { a.OrderId, a.SharedAt })
            .ToListAsync(cancellationToken);

        if (shareLogs.Count == 0)
        {
            return [];
        }

        var orderIds = shareLogs.Select(s => s.OrderId).Distinct().ToList();
        var orders = await db.Orders
            .AsNoTracking()
            .Where(o => orderIds.Contains(o.Id)
                && (o.Status == OrderStatus.AwaitingDesignApproval
                    || o.Status == OrderStatus.AwaitingSampleApproval))
            .Select(o => new { o.Id, o.OrderNo })
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        var decisionLogs = await db.ApprovalLogs
            .AsNoTracking()
            .Where(a => orderIds.Contains(a.OrderId) && a.Decision != null)
            .Select(a => new { a.OrderId, a.At })
            .ToListAsync(cancellationToken);

        var latestDecisionByOrder = decisionLogs
            .GroupBy(x => x.OrderId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.At));

        var results = new List<PendingDecisionCandidate>();
        foreach (var group in shareLogs.GroupBy(s => s.OrderId))
        {
            if (!orders.TryGetValue(group.Key, out var order))
            {
                continue;
            }

            var latestShare = group.First().SharedAt;
            if (latestShare is not { } sharedAt)
            {
                continue;
            }

            if (latestDecisionByOrder.TryGetValue(group.Key, out var lastDecision) && lastDecision >= sharedAt)
            {
                continue;
            }

            results.Add(new PendingDecisionCandidate(order.Id, order.OrderNo, sharedAt));
        }

        return results;
    }

    public async Task<IReadOnlyList<OverdueCreditCandidate>> ListOverdueCreditsAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var receivables = await billing.ListReceivablesAsync(today, cancellationToken);
        return receivables
            .Where(r => r.IsOverdue && r.Balance > 0m && r.OrderStatus != OrderStatus.Cancelled)
            .Select(r => new OverdueCreditCandidate(r.OrderId, r.OrderNo, r.Balance, r.DueDate))
            .ToList();
    }

    public async Task AddAsync(TelegramLinkToken token, CancellationToken cancellationToken = default) =>
        await db.TelegramLinkTokens.AddAsync(token, cancellationToken);

    public Task<TelegramLinkToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        db.TelegramLinkTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task RevokeUnconsumedForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var existing = await db.TelegramLinkTokens
            .Where(t => t.UserId == userId && t.ConsumedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in existing)
        {
            token.Revoke(now);
        }
    }
}
