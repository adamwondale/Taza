using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Models;
using Taza.Application.Features.Suppliers;

namespace Taza.Api.Endpoints;

public static class SuppliersEndpoints
{
    public static IEndpointRouteBuilder MapSuppliersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/suppliers")
            .RequireAuthorization(Permissions.SuppliersManage);

        group.MapGet("", ListAsync)
            .WithName("ListSuppliers")
            .Produces<PagedResult<SupplierDto>>();

        group.MapPost("", CreateAsync)
            .WithName("CreateSupplier")
            .Produces<SupplierDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListSuppliersHandler handler,
        CancellationToken cancellationToken,
        string? q = null,
        int page = 1,
        int pageSize = 20)
    {
        var result = await handler.HandleAsync(new ListSuppliersQuery(q, page, pageSize), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateAsync(
        CreateSupplierCommand command,
        CreateSupplierHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/suppliers/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }
}
