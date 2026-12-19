using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Orders;

namespace Taza.Api.Endpoints;

public static class DesignQueueEndpoints
{
    public static IEndpointRouteBuilder MapDesignQueueEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/design-queue", ListAsync)
            .RequireAuthorization(Permissions.OrdersUploadProof)
            .WithName("ListDesignQueue")
            .Produces<IReadOnlyList<DesignQueueItemDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        endpoints.MapPost("/api/orders/{id:guid}/self-assign", SelfAssignAsync)
            .RequireAuthorization(Permissions.OrdersUploadProof)
            .WithName("SelfAssignOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListDesignQueueHandler handler,
        CancellationToken cancellationToken,
        string? assignee = "me")
    {
        var result = await handler.HandleAsync(new ListDesignQueueQuery(assignee), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> SelfAssignAsync(
        Guid id,
        SelfAssignOrderHandler handler,
        CancellationToken cancellationToken,
        SelfAssignRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new SelfAssignOrderCommand(id, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record SelfAssignRequest(int? RowVersion = null);
}
