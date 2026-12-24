using Hangfire.Dashboard;
using Taza.Domain.Users;

namespace Taza.Api.Auth;

public sealed class SecondManagerHangfireAuthFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var snapshot = CurrentUserHttpAdapter.GetSnapshot(httpContext);
        return snapshot is not null && snapshot.Role == Role.SecondManager;
    }
}
