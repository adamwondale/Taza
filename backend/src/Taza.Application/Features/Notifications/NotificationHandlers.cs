using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Stock;
using Taza.Domain.Common;

namespace Taza.Application.Features.Notifications;

public sealed class ListNotificationsHandler(
    ICurrentUser currentUser,
    INotificationRepository notifications)
{
    public async Task<Result<IReadOnlyList<NotificationDto>>> HandleAsync(
        bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<IReadOnlyList<NotificationDto>>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var items = await notifications.ListForUserAsync(userId, unreadOnly, cancellationToken);
        return Result.Success<IReadOnlyList<NotificationDto>>(
            items.Select(NotificationDto.From).ToList());
    }
}

public sealed class MarkNotificationReadHandler(
    ICurrentUser currentUser,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<NotificationDto>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<NotificationDto>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var notification = await notifications.FindByIdAsync(id, cancellationToken);
        if (notification is null)
        {
            return Result.Failure<NotificationDto>(
                new DomainError("NOT_FOUND", "Notification was not found."));
        }

        if (notification.UserId != userId)
        {
            return Result.Failure<NotificationDto>(
                new DomainError("AUTH_FORBIDDEN", "You cannot modify another user's notification."));
        }

        notification.MarkRead();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(NotificationDto.From(notification));
    }
}
