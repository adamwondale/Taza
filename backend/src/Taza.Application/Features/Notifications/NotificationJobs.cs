using Taza.Application.Common.Behaviors;
using Taza.Domain.Notifications;

namespace Taza.Application.Features.Notifications;

public sealed record DeadlineReminderCandidate(
    Guid OrderId,
    string OrderNo,
    DateOnly DueDate,
    Guid? CurrentAssigneeId);

public sealed record PendingDecisionCandidate(
    Guid OrderId,
    string OrderNo,
    DateTimeOffset SharedAt);

public sealed record OverdueCreditCandidate(
    Guid OrderId,
    string OrderNo,
    decimal Balance,
    DateOnly DueDate);

public interface INotificationReminderSource
{
    Task<IReadOnlyList<DeadlineReminderCandidate>> ListOpenOrdersForDeadlineAsync(
        DateOnly today,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PendingDecisionCandidate>> ListPendingClientDecisionsAsync(
        DateTimeOffset thresholdUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OverdueCreditCandidate>> ListOverdueCreditsAsync(
        DateOnly today,
        CancellationToken cancellationToken = default);
}

public sealed record ReminderRunResult(
    int DeadlineAlerts,
    int DecisionAlerts,
    int CreditAlerts,
    int EnqueuedCount);

public sealed class NotificationJobs(
    INotificationReminderSource source,
    NotificationDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo EatTimeZone = ResolveEatTimeZone();

    public async Task<ReminderRunResult> RunDailyRemindersAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = timeProvider.GetUtcNow();
        var nowEat = TimeZoneInfo.ConvertTime(nowUtc, EatTimeZone);
        var today = DateOnly.FromDateTime(nowEat.DateTime);
        var dayKey = today.ToString("yyyy-MM-dd");

        var deadlineAlerts = 0;
        var decisionAlerts = 0;
        var creditAlerts = 0;
        var enqueuedCount = 0;

        var openOrders = await source.ListOpenOrdersForDeadlineAsync(today, cancellationToken);
        foreach (var order in openOrders)
        {
            string? eventType = null;
            if (order.DueDate == today.AddDays(2))
            {
                eventType = NotificationTypes.DeadlineInTwoDays;
            }
            else if (order.DueDate < today)
            {
                eventType = NotificationTypes.DeadlinePassed;
            }

            if (eventType is null)
            {
                continue;
            }

            var dispatched = await dispatcher.EnqueueEventAsync(
                new NotificationDispatchRequest(
                    eventType,
                    new RecipientContext(CurrentAssigneeId: order.CurrentAssigneeId),
                    new NotificationTemplateContext(OrderId: order.OrderId, OrderNo: order.OrderNo),
                    EntityType: "Order",
                    EntityId: order.OrderId,
                    DedupeKeyPrefix: $"{eventType}:{order.OrderId}:{dayKey}"),
                cancellationToken);

            if (dispatched.EnqueuedCount > 0)
            {
                deadlineAlerts++;
                enqueuedCount += dispatched.EnqueuedCount;
            }
        }

        var decisionThreshold = nowUtc.AddDays(-3);
        var pendingDecisions = await source.ListPendingClientDecisionsAsync(decisionThreshold, cancellationToken);
        foreach (var proof in pendingDecisions)
        {
            var dispatched = await dispatcher.EnqueueEventAsync(
                new NotificationDispatchRequest(
                    NotificationTypes.ClientDecisionPending,
                    new RecipientContext(),
                    new NotificationTemplateContext(OrderId: proof.OrderId, OrderNo: proof.OrderNo),
                    EntityType: "Order",
                    EntityId: proof.OrderId,
                    DedupeKeyPrefix: $"{NotificationTypes.ClientDecisionPending}:{proof.OrderId}:{dayKey}"),
                cancellationToken);

            if (dispatched.EnqueuedCount > 0)
            {
                decisionAlerts++;
                enqueuedCount += dispatched.EnqueuedCount;
            }
        }

        var overdueCredits = await source.ListOverdueCreditsAsync(today, cancellationToken);
        foreach (var credit in overdueCredits)
        {
            var dispatched = await dispatcher.EnqueueEventAsync(
                new NotificationDispatchRequest(
                    NotificationTypes.CreditOverdue,
                    new RecipientContext(DayOfWeekInEat: today.DayOfWeek),
                    new NotificationTemplateContext(
                        OrderId: credit.OrderId,
                        OrderNo: credit.OrderNo,
                        Amount: credit.Balance),
                    EntityType: "Order",
                    EntityId: credit.OrderId,
                    DedupeKeyPrefix: $"{NotificationTypes.CreditOverdue}:{credit.OrderId}:{dayKey}"),
                cancellationToken);

            if (dispatched.EnqueuedCount > 0)
            {
                creditAlerts++;
                enqueuedCount += dispatched.EnqueuedCount;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new ReminderRunResult(deadlineAlerts, decisionAlerts, creditAlerts, enqueuedCount);
    }

    private static TimeZoneInfo ResolveEatTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("E. Africa Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("EAT", TimeSpan.FromHours(3), "East Africa Time", "EAT");
            }
        }
    }
}
