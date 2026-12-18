using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Models;
using Taza.Application.Features.Items;

namespace Taza.Api.Endpoints;

public static class ItemsEndpoints
{
    public static IEndpointRouteBuilder MapItemsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/locations", ListLocationsAsync)
            .RequireAuthorization(Permissions.ItemsView)
            .WithName("ListLocations")
            .Produces<IReadOnlyList<LocationDto>>();

        var group = endpoints.MapGroup("/api/items");

        group.MapGet("", ListAsync)
            .RequireAuthorization(Permissions.ItemsView)
            .WithName("ListItems")
            .Produces<PagedResult<ItemDto>>();

        group.MapGet("/{id:guid}", GetAsync)
            .RequireAuthorization(Permissions.ItemsView)
            .WithName("GetItem")
            .Produces<ItemDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("", CreateAsync)
            .RequireAuthorization(Permissions.ItemsManage)
            .WithName("CreateItem")
            .Produces<ItemDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .RequireAuthorization(Permissions.ItemsManage)
            .WithName("UpdateItem")
            .Produces<ItemDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}/locations", SetLocationsAsync)
            .RequireAuthorization(Permissions.ItemsManage)
            .WithName("SetItemLocations")
            .Produces<ItemDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> ListLocationsAsync(
        ListLocationsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ListAsync(
        ListItemsHandler handler,
        CancellationToken cancellationToken,
        string? q = null,
        string? category = null,
        bool? active = null,
        int page = 1,
        int pageSize = 20)
    {
        var result = await handler.HandleAsync(new ListItemsQuery(q, category, active, page, pageSize), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetAsync(
        Guid id,
        GetItemHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetItemQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateAsync(
        CreateItemCommand command,
        CreateItemHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/items/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateItemRequest request,
        UpdateItemHandler handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateItemCommand(
            id,
            request.Code,
            request.NameEn,
            request.NameAm,
            request.Category,
            request.Unit,
            request.StandardCost,
            request.Active);

        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> SetLocationsAsync(
        Guid id,
        SetItemLocationsRequest request,
        SetItemLocationsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SetItemLocationsCommand(id, request.Locations), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record UpdateItemRequest(
        string Code,
        string NameEn,
        string NameAm,
        string Category,
        string Unit,
        decimal StandardCost,
        bool Active);

    public sealed record SetItemLocationsRequest(IReadOnlyList<ItemLocationInput> Locations);
}
