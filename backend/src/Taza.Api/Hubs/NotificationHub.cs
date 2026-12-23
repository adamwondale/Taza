using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Taza.Api.Auth;

namespace Taza.Api.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
    public static string UserGroup(Guid userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        var httpContext = Context.GetHttpContext();
        var snapshot = httpContext is not null ? CurrentUserHttpAdapter.GetSnapshot(httpContext) : null;
        var userId = snapshot?.UserId;

        if (userId is null && Guid.TryParse(Context.User?.FindFirst("sub")?.Value, out var subId))
        {
            userId = subId;
        }

        if (userId is not { } id)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(id), Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}
