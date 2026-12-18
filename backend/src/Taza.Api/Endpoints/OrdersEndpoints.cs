using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Models;
using Taza.Application.Features.Orders;
using Taza.Domain.Orders;

namespace Taza.Api.Endpoints;

public static class OrdersEndpoints
{
    public static IEndpointRouteBuilder MapOrdersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/orders");

        group.MapGet("", ListAsync)
            .RequireAuthorization(Permissions.OrdersView)
            .WithName("ListOrders")
            .Produces<PagedResult<OrderDto>>();

        group.MapGet("/{id:guid}", GetAsync)
            .RequireAuthorization(Permissions.OrdersView)
            .WithName("GetOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("", CreateAsync)
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithName("CreateOrder")
            .Produces<OrderDetailDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithName("UpdateOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/hold", HoldAsync)
            .RequireAuthorization(Permissions.OrdersHold)
            .WithName("HoldOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/resume", ResumeAsync)
            .RequireAuthorization(Permissions.OrdersHold)
            .WithName("ResumeOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/cancel", CancelAsync)
            .RequireAuthorization(Permissions.OrdersCancel)
            .WithName("CancelOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/duplicate", DuplicateAsync)
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithName("DuplicateOrder")
            .Produces<OrderDetailDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListOrdersHandler handler,
        CancellationToken cancellationToken,
        OrderStatus? status = null,
        OrderCategory? category = null,
        Guid? clientId = null,
        bool? overdue = null,
        string? q = null,
        int page = 1,
        int pageSize = 20)
    {
        var result = await handler.HandleAsync(
            new ListOrdersQuery(status, category, clientId, overdue, q, page, pageSize),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetAsync(
        Guid id,
        GetOrderHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetOrderQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateAsync(
        CreateOrderCommand command,
        CreateOrderHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/orders/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateOrderRequest request,
        UpdateOrderHandler handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateOrderCommand(
            id,
            request.ClientId,
            request.Title,
            request.Specifications,
            request.Deadline,
            request.Priority,
            request.PaymentTerms,
            request.DepositPercent,
            request.DepositGate,
            request.SampleRequired,
            request.Discount,
            request.Lines,
            request.RowVersion);

        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> HoldAsync(
        Guid id,
        HoldOrderHandler handler,
        CancellationToken cancellationToken,
        OrderActionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new HoldOrderCommand(id, request?.Reason, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ResumeAsync(
        Guid id,
        ResumeOrderHandler handler,
        CancellationToken cancellationToken,
        OrderActionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new ResumeOrderCommand(id, request?.Reason, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CancelAsync(
        Guid id,
        CancelOrderHandler handler,
        CancellationToken cancellationToken,
        OrderActionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new CancelOrderCommand(id, request?.Reason, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> DuplicateAsync(
        Guid id,
        DuplicateOrderHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new DuplicateOrderCommand(id), cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/orders/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record UpdateOrderRequest(
        Guid ClientId,
        string Title,
        OrderSpecificationsDto? Specifications,
        DateOnly Deadline,
        OrderPriority Priority,
        PaymentTerms PaymentTerms,
        int DepositPercent,
        DepositGate DepositGate,
        bool SampleRequired,
        decimal Discount,
        IReadOnlyList<OrderLineInputDto>? Lines,
        int? RowVersion = null);

    public sealed record OrderActionRequest(string? Reason = null, int? RowVersion = null);
}
