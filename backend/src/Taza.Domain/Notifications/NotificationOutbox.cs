namespace Taza.Domain.Notifications;

public static class NotificationChannels
{
    public const string InApp = "in_app";
    public const string Telegram = "telegram";
}

public enum OutboxStatus
{
    Pending,
    Delivered,
    Failed,
}

public sealed class NotificationOutbox
{
    private NotificationOutbox()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string EventType { get; private set; } = string.Empty;

    public string Channel { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public string? EntityType { get; private set; }

    public Guid? EntityId { get; private set; }

    public string? DedupeKey { get; private set; }

    public long? TelegramChatId { get; private set; }

    public OutboxStatus Status { get; private set; }

    public int AttemptCount { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public static NotificationOutbox Create(
        Guid userId,
        string eventType,
        string channel,
        string title,
        string body,
        string? entityType,
        Guid? entityId,
        DateTimeOffset createdAt,
        string? dedupeKey = null,
        long? telegramChatId = null) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            EventType = NotificationTypes.NormalizeType(eventType),
            Channel = channel.Trim().ToLowerInvariant(),
            Title = title.Trim(),
            Body = body.Trim(),
            EntityType = string.IsNullOrWhiteSpace(entityType) ? null : entityType.Trim(),
            EntityId = entityId,
            DedupeKey = string.IsNullOrWhiteSpace(dedupeKey) ? null : dedupeKey.Trim(),
            TelegramChatId = telegramChatId,
            Status = OutboxStatus.Pending,
            AttemptCount = 0,
            NextAttemptAt = createdAt,
            LastError = null,
            CreatedAt = createdAt,
            DeliveredAt = null,
        };

    public void MarkDelivered(DateTimeOffset deliveredAt)
    {
        Status = OutboxStatus.Delivered;
        DeliveredAt = deliveredAt;
        LastError = null;
    }

    public void RecordFailure(string error, DateTimeOffset now, int maxAttempts = 5)
    {
        AttemptCount++;
        LastError = string.IsNullOrWhiteSpace(error) ? "Delivery failed." : error.Trim();

        if (AttemptCount >= maxAttempts)
        {
            Status = OutboxStatus.Failed;
            return;
        }

        Status = OutboxStatus.Pending;
        var backoff = TimeSpan.FromSeconds(Math.Pow(2, AttemptCount) * 30);
        NextAttemptAt = now.Add(backoff);
    }
}
