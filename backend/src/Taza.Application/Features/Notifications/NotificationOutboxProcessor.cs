using Taza.Application.Common.Behaviors;
using Taza.Domain.Notifications;

namespace Taza.Application.Features.Notifications;

public sealed record OutboxProcessResult(int Processed, int Delivered, int Retried, int Failed);

public sealed class NotificationOutboxProcessor(
    INotificationOutboxRepository outbox,
    INotificationRepository notifications,
    INotificationPusher pusher,
    ITelegramSender telegramSender,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<OutboxProcessResult> ProcessDueAsync(
        int batchSize = 100,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var due = await outbox.ListDueAsync(now, batchSize, cancellationToken);
        if (due.Count == 0)
        {
            return new OutboxProcessResult(0, 0, 0, 0);
        }

        var delivered = 0;
        var retried = 0;
        var failed = 0;
        var pendingPushes = new List<(Guid UserId, NotificationPushDto Payload)>();

        foreach (var entry in due)
        {
            if (string.Equals(entry.Channel, NotificationChannels.InApp, StringComparison.OrdinalIgnoreCase))
            {
                var notification = Notification.Create(
                    entry.UserId,
                    entry.EventType,
                    entry.Title,
                    entry.Body,
                    entry.EntityType,
                    entry.EntityId,
                    now);

                await notifications.AddRangeAsync([notification], cancellationToken);
                entry.MarkDelivered(now);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                pendingPushes.Add((
                    entry.UserId,
                    new NotificationPushDto(
                        notification.Id,
                        notification.Type,
                        notification.Title,
                        notification.Body,
                        notification.EntityType,
                        notification.EntityId,
                        notification.IsRead,
                        notification.CreatedAt)));
                delivered++;
                continue;
            }

            if (string.Equals(entry.Channel, NotificationChannels.Telegram, StringComparison.OrdinalIgnoreCase))
            {
                if (entry.TelegramChatId is not { } chatId)
                {
                    entry.MarkDelivered(now);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    delivered++;
                    continue;
                }

                try
                {
                    await telegramSender.SendAsync(chatId, entry.Body, cancellationToken);
                    entry.MarkDelivered(now);
                    delivered++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    entry.RecordFailure(ex.Message, now);
                    if (entry.Status == OutboxStatus.Failed)
                    {
                        failed++;
                    }
                    else
                    {
                        retried++;
                    }
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
                continue;
            }

            entry.RecordFailure($"Unsupported notification channel '{entry.Channel}'.", now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (entry.Status == OutboxStatus.Failed)
            {
                failed++;
            }
            else
            {
                retried++;
            }
        }

        foreach (var (userId, payload) in pendingPushes)
        {
            try
            {
                await pusher.PushAsync(userId, payload, cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // SignalR push failure must never roll back persisted in-app notifications.
            }
        }

        return new OutboxProcessResult(due.Count, delivered, retried, failed);
    }
}
