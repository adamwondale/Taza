using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Stock;

namespace Taza.Api.Endpoints;

public static class StockEndpoints
{
    public static IEndpointRouteBuilder MapStockEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/stock");

        group.MapGet("", ListBalancesAsync)
            .RequireAuthorization(Permissions.StockView)
            .WithName("ListStockBalances")
            .Produces<IReadOnlyList<StockBalanceDto>>();

        group.MapPost("/in", StockInAsync)
            .RequireAuthorization(Permissions.StockManageOwn)
            .WithName("StockIn")
            .Produces<StockBalanceDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/movements", ListMovementsAsync)
            .RequireAuthorization(Permissions.StockView)
            .WithName("ListStockMovements")
            .Produces<IReadOnlyList<StockMovementDto>>();

        group.MapGet("/damage-requests", ListDamageRequestsAsync)
            .RequireAuthorization(Permissions.StockView)
            .WithName("ListDamageRequests")
            .Produces<IReadOnlyList<DamageRequestDto>>();

        group.MapPost("/damage-requests", CreateDamageRequestAsync)
            .RequireAuthorization(Permissions.StockRequestDamage)
            .WithName("CreateDamageRequest")
            .Produces<DamageRequestDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/damage-requests/{id:guid}/decision", DecideDamageRequestAsync)
            .RequireAuthorization(Permissions.StockApproveDamage)
            .WithName("DecideDamageRequest")
            .Produces<DamageRequestDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/transfers", ListTransfersAsync)
            .RequireAuthorization(Permissions.StockView)
            .WithName("ListTransfers")
            .Produces<IReadOnlyList<StockTransferDto>>();

        group.MapPost("/transfers", CreateTransferAsync)
            .RequireAuthorization(Permissions.StockManageOwn)
            .WithName("CreateTransfer")
            .Produces<StockTransferDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/transfers/{id:guid}/receive", ReceiveTransferAsync)
            .RequireAuthorization(Permissions.StockManageOwn)
            .WithName("ReceiveTransfer")
            .Produces<StockTransferDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/counts", SubmitStockCountAsync)
            .RequireAuthorization(Permissions.StockCount)
            .WithName("SubmitStockCount")
            .Produces<StockCountDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/counts/{id:guid}", GetStockCountAsync)
            .RequireAuthorization(Permissions.StockCount)
            .WithName("GetStockCount")
            .Produces<StockCountDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> ListBalancesAsync(
        ListStockBalancesHandler handler,
        CancellationToken cancellationToken,
        string? location = null,
        string? item = null,
        string? state = null)
    {
        var result = await handler.HandleAsync(
            new ListStockBalancesQuery(location, item, state),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> StockInAsync(
        StockInRequest request,
        StockInHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new StockInCommand(
                request.ItemId ?? Guid.Empty,
                request.LocationCode ?? string.Empty,
                request.Quantity,
                request.UnitCost,
                request.SupplierId,
                request.Reference,
                request.Date),
            cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/stock?location={result.Value.LocationCode}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ListMovementsAsync(
        ListStockMovementsHandler handler,
        CancellationToken cancellationToken,
        Guid? itemId = null,
        string? location = null,
        DateOnly? from = null,
        DateOnly? to = null)
    {
        var result = await handler.HandleAsync(
            new ListStockMovementsQuery(itemId, location, from, to),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ListDamageRequestsAsync(
        ListDamageRequestsHandler handler,
        CancellationToken cancellationToken,
        string? status = null,
        string? location = null)
    {
        var result = await handler.HandleAsync(
            new ListDamageRequestsQuery(status, location),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateDamageRequestAsync(
        CreateDamageRequestBody request,
        CreateDamageRequestHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new CreateDamageRequestCommand(
                request.ItemId ?? Guid.Empty,
                request.LocationCode ?? string.Empty,
                request.Quantity,
                request.Reason ?? string.Empty,
                request.PhotoFileId ?? Guid.Empty),
            cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/stock/damage-requests/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> DecideDamageRequestAsync(
        Guid id,
        DecideDamageRequestBody request,
        DecideDamageRequestHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new DecideDamageRequestCommand(id, request.Decision ?? string.Empty, request.Note),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ListTransfersAsync(
        ListTransfersHandler handler,
        CancellationToken cancellationToken,
        string? status = null,
        string? location = null)
    {
        var result = await handler.HandleAsync(
            new ListTransfersQuery(status, location),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateTransferAsync(
        CreateTransferRequest request,
        CreateTransferHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new CreateTransferCommand(
                request.ItemId ?? Guid.Empty,
                request.From ?? string.Empty,
                request.To ?? string.Empty,
                request.Quantity),
            cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/stock/transfers/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ReceiveTransferAsync(
        Guid id,
        ReceiveTransferHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ReceiveTransferCommand(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> SubmitStockCountAsync(
        SubmitStockCountRequest request,
        SubmitStockCountHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SubmitStockCountCommand(
                request.LocationCode ?? string.Empty,
                request.Lines ?? []),
            cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/stock/counts/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetStockCountAsync(
        Guid id,
        GetStockCountHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetStockCountQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record StockInRequest(
        Guid? ItemId = null,
        string? LocationCode = null,
        decimal Quantity = 0m,
        decimal? UnitCost = null,
        Guid? SupplierId = null,
        string? Reference = null,
        DateOnly? Date = null);

    public sealed record CreateDamageRequestBody(
        Guid? ItemId = null,
        string? LocationCode = null,
        decimal Quantity = 0m,
        string? Reason = null,
        Guid? PhotoFileId = null);

    public sealed record DecideDamageRequestBody(
        string? Decision = null,
        string? Note = null);

    public sealed record CreateTransferRequest(
        Guid? ItemId = null,
        string? From = null,
        string? To = null,
        decimal Quantity = 0m);

    public sealed record SubmitStockCountRequest(
        string? LocationCode = null,
        IReadOnlyList<StockCountLineInput>? Lines = null);
}
