using Taza.Application.Common.Auth;
using Taza.Domain.Notifications;
using Taza.Domain.Users;

namespace Taza.Application.Features.Notifications;

public sealed record NotificationUserInfo(
    Guid UserId,
    Role Role,
    int Floor,
    bool IsActive,
    string Language,
    long? TelegramChatId,
    IReadOnlyCollection<string> MutedTypes);

public interface INotificationDirectory
{
    Task<IReadOnlyList<NotificationUserInfo>> ListUsersAsync(CancellationToken cancellationToken = default);
}

public sealed record NotificationDispatchRequest(
    string EventType,
    RecipientContext Recipients,
    NotificationTemplateContext Template,
    string? EntityType = null,
    Guid? EntityId = null,
    string? DedupeKeyPrefix = null,
    bool PersistInAppImmediately = false,
    IReadOnlyCollection<Guid>? ExplicitRecipientIds = null);

public sealed record DispatchResult(
    int EnqueuedCount,
    IReadOnlyList<NotificationPushDto> ImmediatePushes,
    IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> KeyedPushes);

public sealed class NotificationDispatcher(
    INotificationDirectory directory,
    INotificationRepository notifications,
    INotificationOutboxRepository outbox,
    TimeProvider timeProvider)
{
    public async Task<DispatchResult> EnqueueEventAsync(
        NotificationDispatchRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var users = await directory.ListUsersAsync(cancellationToken);
        var usersById = users.ToDictionary(u => u.UserId);

        IReadOnlyList<Guid> recipientIds;
        if (request.ExplicitRecipientIds is { Count: > 0 } explicitIds)
        {
            recipientIds = explicitIds
                .Where(id => usersById.TryGetValue(id, out var user) && user.IsActive)
                .Distinct()
                .ToArray();
        }
        else
        {
            var candidates = users
                .Select(u => new RecipientCandidate(u.UserId, u.Role, u.Floor, u.IsActive))
                .ToList();
            recipientIds = NotificationRecipientResolver.Resolve(request.EventType, candidates, request.Recipients);
        }

        if (recipientIds.Count == 0)
        {
            return new DispatchResult(0, [], []);
        }

        var immediateNotifications = new List<Notification>();
        var immediatePushes = new List<NotificationPushDto>();
        var keyedPushes = new List<(Guid UserId, NotificationPushDto Payload)>();
        var outboxEntries = new List<NotificationOutbox>();
        var normalizedType = NotificationTypes.NormalizeType(request.EventType);

        foreach (var recipientId in recipientIds)
        {
            if (!usersById.TryGetValue(recipientId, out var user) || !user.IsActive)
            {
                continue;
            }

            if (!NotificationTypes.ShouldDeliver(normalizedType, user.MutedTypes))
            {
                continue;
            }

            var canViewPrices = PermissionMatrix.HasPermission(user.Role, Permissions.PricesView);
            var rendered = NotificationTemplates.Render(normalizedType, user.Language, canViewPrices, request.Template);

            var inAppDedupeKey = BuildDedupeKey(request.DedupeKeyPrefix, NotificationChannels.InApp, recipientId);
            if (inAppDedupeKey is null || !await outbox.ExistsByDedupeKeyAsync(inAppDedupeKey, cancellationToken))
            {
                var inAppEntry = NotificationOutbox.Create(
                    recipientId,
                    normalizedType,
                    NotificationChannels.InApp,
                    rendered.Title,
                    rendered.Body,
                    request.EntityType,
                    request.EntityId,
                    now,
                    dedupeKey: inAppDedupeKey);

                if (request.PersistInAppImmediately)
                {
                    var notification = Notification.Create(
                        recipientId,
                        normalizedType,
                        rendered.Title,
                        rendered.Body,
                        request.EntityType,
                        request.EntityId,
                        now);
                    immediateNotifications.Add(notification);
                    var pushDto = new NotificationPushDto(
                        notification.Id,
                        notification.Type,
                        notification.Title,
                        notification.Body,
                        notification.EntityType,
                        notification.EntityId,
                        notification.IsRead,
                        notification.CreatedAt);
                    immediatePushes.Add(pushDto);
                    keyedPushes.Add((recipientId, pushDto));
                    inAppEntry.MarkDelivered(now);
                }

                outboxEntries.Add(inAppEntry);
            }

            if (user.TelegramChatId is { } chatId)
            {
                var telegramDedupeKey = BuildDedupeKey(request.DedupeKeyPrefix, NotificationChannels.Telegram, recipientId);
                if (telegramDedupeKey is null || !await outbox.ExistsByDedupeKeyAsync(telegramDedupeKey, cancellationToken))
                {
                    outboxEntries.Add(NotificationOutbox.Create(
                        recipientId,
                        normalizedType,
                        NotificationChannels.Telegram,
                        rendered.Title,
                        rendered.TelegramText,
                        request.EntityType,
                        request.EntityId,
                        now,
                        dedupeKey: telegramDedupeKey,
                        telegramChatId: chatId));
                }
            }
        }

        if (immediateNotifications.Count > 0)
        {
            await notifications.AddRangeAsync(immediateNotifications, cancellationToken);
        }

        if (outboxEntries.Count > 0)
        {
            await outbox.AddRangeAsync(outboxEntries, cancellationToken);
        }

        return new DispatchResult(outboxEntries.Count, immediatePushes, keyedPushes);
    }

    private static string? BuildDedupeKey(string? prefix, string channel, Guid userId) =>
        string.IsNullOrWhiteSpace(prefix)
            ? null
            : $"{prefix.Trim()}:{channel}:{userId}";

    public static async Task PushAllSafeAsync(
        INotificationPusher? pusher,
        IReadOnlyList<NotificationPushDto> pushes,
        IReadOnlyList<(Guid UserId, NotificationPushDto Payload)>? keyedPushes = null,
        CancellationToken cancellationToken = default)
    {
        if (pusher is null)
        {
            return;
        }

        if (keyedPushes is { Count: > 0 })
        {
            foreach (var (userId, payload) in keyedPushes)
            {
                try
                {
                    await pusher.PushAsync(userId, payload, cancellationToken);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // SignalR push failure must never break committed domain operations.
                }
            }
        }

        _ = pushes;
    }
}
