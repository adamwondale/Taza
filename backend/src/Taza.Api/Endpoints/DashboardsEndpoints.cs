using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Application.Features.Dashboards;

namespace Taza.Api.Endpoints;

public static class DashboardsEndpoints
{
    public static IEndpointRouteBuilder MapDashboardsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dashboards");

        group.MapGet("/manager", GetManagerAsync)
            .RequireAuthorization(Permissions.OrdersView)
            .WithName("GetManagerDashboard")
            .Produces<ManagerDashboardDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/floor", GetFloorAsync)
            .RequireAuthorization(Permissions.TicketsViewOwn)
            .WithName("GetFloorDashboard")
            .Produces<FloorDashboardData>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/designer", GetDesignerAsync)
            .RequireAuthorization(Permissions.OrdersUploadProof)
            .WithName("GetDesignerDashboard")
            .Produces<DesignerDashboardData>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return endpoints;
    }

    private static async Task<IResult> GetManagerAsync(
        GetManagerDashboardHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetFloorAsync(
        GetFloorDashboardHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetDesignerAsync(
        GetDesignerDashboardHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }
}
