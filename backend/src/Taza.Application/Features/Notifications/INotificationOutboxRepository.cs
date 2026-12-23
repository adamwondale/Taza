using Taza.Domain.Notifications;

namespace Taza.Application.Features.Notifications;

public interface INotificationOutboxRepository
{
    Task AddRangeAsync(
        IEnumerable<NotificationOutbox> entries,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationOutbox>> ListDueAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByDedupeKeyAsync(
        string dedupeKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationOutbox>> ListAllForTestingAsync(
        string? channel = null,
        Guid? userId = null,
        string? eventType = null,
        CancellationToken cancellationToken = default);
}
