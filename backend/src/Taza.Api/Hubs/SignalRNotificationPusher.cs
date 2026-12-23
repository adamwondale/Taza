using Microsoft.AspNetCore.SignalR;
using Taza.Application.Features.Notifications;

namespace Taza.Api.Hubs;

internal sealed class SignalRNotificationPusher(IHubContext<NotificationHub> hubContext) : INotificationPusher
{
    public Task PushAsync(Guid userId, NotificationPushDto payload, CancellationToken cancellationToken = default) =>
        hubContext.Clients
            .Group(NotificationHub.UserGroup(userId))
            .SendAsync("notification", payload, cancellationToken);
}
