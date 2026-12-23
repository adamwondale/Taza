using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Application.Common.Models;
using Taza.Application.Features.Audit;

namespace Taza.Api.Endpoints;

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/audit");

        group.MapGet("", ListAsync)
            .RequireAuthorization(Permissions.AuditView)
            .WithName("ListAuditLogs")
            .Produces<PagedResult<AuditLogDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListAuditLogsHandler handler,
        CancellationToken cancellationToken,
        string? entity = null,
        string? entityId = null,
        Guid? userId = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int page = 1,
        int pageSize = 50)
    {
        var result = await handler.HandleAsync(
            new ListAuditLogsQuery(entity, entityId, userId, from, to, page, pageSize),
            cancellationToken);

        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }
}
