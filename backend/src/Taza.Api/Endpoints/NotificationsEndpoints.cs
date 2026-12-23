using Taza.Api.Errors;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Stock;

namespace Taza.Api.Endpoints;

public static class NotificationsEndpoints
{
    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/notifications")
            .RequireAuthorization();

        group.MapGet("", ListAsync)
            .WithName("ListNotifications")
            .Produces<IReadOnlyList<NotificationDto>>();

        group.MapPost("/{id:guid}/read", MarkReadAsync)
            .WithName("MarkNotificationRead")
            .Produces<NotificationDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/read-all", MarkAllReadAsync)
            .WithName("MarkAllNotificationsRead")
            .Produces<object>();

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListNotificationsHandler handler,
        CancellationToken cancellationToken,
        bool? unreadOnly = null)
    {
        var result = await handler.HandleAsync(unreadOnly ?? false, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> MarkReadAsync(
        Guid id,
        MarkNotificationReadHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> MarkAllReadAsync(
        MarkAllNotificationsReadHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new { updated = result.Value })
            : ProblemDetailsMapper.ToResult(result.Error!);
    }
}
