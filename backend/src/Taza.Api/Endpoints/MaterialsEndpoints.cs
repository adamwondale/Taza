using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Materials;
using Taza.Domain.Orders;

namespace Taza.Api.Endpoints;

internal static class MaterialsEndpoints
{
    public static IEndpointRouteBuilder MapMaterialsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/orders")
            .WithTags("Materials");

        group.MapGet("/{id:guid}/materials", GetMaterialsAsync)
            .RequireAuthorization(Permissions.OrdersView)
            .WithName("GetOrderMaterials")
            .Produces<OrderMaterialsDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/materials/usage", GetUsageAsync)
            .RequireAuthorization(Permissions.OrdersView)
            .WithName("GetOrderMaterialUsage")
            .Produces<OrderMaterialUsageDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}/materials", ReplaceMaterialsAsync)
            .RequireAuthorization(Permissions.OrdersDefineMaterials)
            .WithName("ReplaceOrderMaterials")
            .Produces<OrderMaterialsDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/materials/{lineId:guid}/receipts", RecordReceiptAsync)
            .RequireAuthorization(Permissions.OrdersReceiveClientMaterial)
            .WithName("RecordClientMaterialReceipt")
            .Produces<OrderMaterialsDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static async Task<IResult> GetMaterialsAsync(
        Guid id,
        GetOrderMaterialsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetOrderMaterialsQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetUsageAsync(
        Guid id,
        GetOrderMaterialUsageHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetOrderMaterialUsageQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ReplaceMaterialsAsync(
        Guid id,
        ReplaceOrderMaterialsRequest request,
        ReplaceOrderMaterialsHandler handler,
        CancellationToken cancellationToken)
    {
        var lines = (request.Lines ?? [])
            .Select(l => new MaterialLineInput(
                l.Id,
                l.OrderLineId,
                l.ItemId,
                l.Description ?? string.Empty,
                l.Quantity,
                l.Unit ?? string.Empty,
                l.Source,
                l.Stage))
            .ToList();

        var result = await handler.HandleAsync(new ReplaceOrderMaterialsCommand(id, lines), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> RecordReceiptAsync(
        Guid id,
        Guid lineId,
        RecordClientReceiptRequest request,
        RecordClientMaterialReceiptHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new RecordClientReceiptCommand(id, lineId, request.QtyReceived, request.ConditionNote),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }
}

public sealed record MaterialLineRequest(
    Guid? Id = null,
    Guid? OrderLineId = null,
    Guid? ItemId = null,
    string? Description = null,
    decimal Quantity = 0m,
    string? Unit = null,
    MaterialSource Source = MaterialSource.Taza,
    MaterialStage Stage = MaterialStage.Production);

public sealed record ReplaceOrderMaterialsRequest(
    IReadOnlyList<MaterialLineRequest>? Lines = null);

public sealed record RecordClientReceiptRequest(
    decimal QtyReceived = 0m,
    string? ConditionNote = null);

public sealed record MaterialAdjustmentRequest(
    Guid MaterialRequirementId = default,
    decimal Quantity = 0m,
    string? Notes = null);
