using Taza.Domain.Notifications;

namespace Taza.Application.Features.Notifications;

public interface INotificationRepository
{
    Task AddRangeAsync(IEnumerable<Notification> notifications, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Notification>> ListForUserAsync(
        Guid userId,
        bool unreadOnly,
        CancellationToken cancellationToken = default);

    Task<Notification?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<int> MarkAllReadForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAlertRecipientIdsAsync(
        int locationFloor,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetManagerRecipientIdsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetProductionCompletedRecipientIdsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetChequeBouncedRecipientIdsAsync(
        CancellationToken cancellationToken = default);
}
