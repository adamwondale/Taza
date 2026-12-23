namespace Taza.Application.Features.Notifications;

/// <summary>
/// Strictly non-priced SignalR notification payload (SEED-261201-xbp).
/// Never add money/decimal/price properties to this record.
/// </summary>
public sealed record NotificationPushDto(
    Guid Id,
    string Type,
    string Title,
    string Body,
    string? EntityType,
    Guid? EntityId,
    bool IsRead,
    DateTimeOffset CreatedAt);

public interface INotificationPusher
{
    Task PushAsync(Guid userId, NotificationPushDto payload, CancellationToken cancellationToken = default);
}
