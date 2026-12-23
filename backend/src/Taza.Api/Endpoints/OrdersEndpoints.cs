using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Models;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Tickets;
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

        group.MapPost("/{id:guid}/actions/start-design", StartDesignAsync)
            .RequireAuthorization(Permissions.OrdersStartDesign)
            .WithName("StartDesign")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/upload-proof", UploadProofAsync)
            .RequireAuthorization(Permissions.OrdersUploadProof)
            .WithName("UploadProof")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/mark-proof-shared", MarkProofSharedAsync)
            .RequireAuthorization(Permissions.OrdersLogDecision)
            .WithName("MarkProofShared")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/log-design-decision", LogDesignDecisionAsync)
            .RequireAuthorization(Permissions.OrdersLogDecision)
            .WithName("LogDesignDecision")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/skip-sample", SkipSampleAsync)
            .RequireAuthorization(Permissions.OrdersSkipSample)
            .WithName("SkipSample")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/mark-sample-presented", MarkSamplePresentedAsync)
            .RequireAuthorization(Permissions.OrdersLogDecision)
            .WithName("MarkSamplePresented")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/log-sample-decision", LogSampleDecisionAsync)
            .RequireAuthorization(Permissions.OrdersLogDecision)
            .WithName("LogSampleDecision")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/authorize-mass-production", AuthorizeMassProductionAsync)
            .RequireAuthorization(Permissions.OrdersAuthorizeProduction)
            .WithName("AuthorizeMassProduction")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{id:guid}/authorization-preview", GetAuthorizationPreviewAsync)
            .RequireAuthorization(Permissions.OrdersAuthorizeProduction)
            .WithName("GetAuthorizationPreview")
            .Produces<AuthorizationPreviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/actions/report-production-complete", ReportProductionCompleteAsync)
            .RequireAuthorization(Permissions.TicketsComplete)
            .WithName("ReportProductionComplete")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/record-delivery", RecordDeliveryAsync)
            .RequireAuthorization(Permissions.OrdersDeliver)
            .WithName("RecordDelivery")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/actions/close-order", CloseOrderAsync)
            .RequireAuthorization(Permissions.OrdersClose)
            .WithName("CloseOrder")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPatch("/{id:guid}/sample-required", UpdateSampleRequiredAsync)
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithName("UpdateSampleRequired")
            .Produces<OrderDetailDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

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

    private static async Task<IResult> StartDesignAsync(
        Guid id,
        StartDesignHandler handler,
        CancellationToken cancellationToken,
        StartDesignRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new StartDesignCommand(id, request?.DesignerId, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UploadProofAsync(
        Guid id,
        UploadProofHandler handler,
        CancellationToken cancellationToken,
        UploadProofRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new UploadProofCommand(id, request?.FileIds, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> MarkProofSharedAsync(
        Guid id,
        MarkProofSharedHandler handler,
        CancellationToken cancellationToken,
        MarkProofSharedRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new MarkProofSharedCommand(id, request?.Channel, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> LogDesignDecisionAsync(
        Guid id,
        LogDesignDecisionHandler handler,
        CancellationToken cancellationToken,
        LogDesignDecisionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new LogDesignDecisionCommand(
                id,
                request?.Decision,
                request?.ClientContact,
                request?.Notes,
                request?.Reason,
                request?.EvidenceFileId,
                request?.Outcome,
                request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> SkipSampleAsync(
        Guid id,
        SkipSampleHandler handler,
        CancellationToken cancellationToken,
        OrderActionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new SkipSampleCommand(id, request?.Reason, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> MarkSamplePresentedAsync(
        Guid id,
        MarkSamplePresentedHandler handler,
        CancellationToken cancellationToken,
        OrderActionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new MarkSamplePresentedCommand(id, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> LogSampleDecisionAsync(
        Guid id,
        LogSampleDecisionHandler handler,
        CancellationToken cancellationToken,
        LogSampleDecisionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new LogSampleDecisionCommand(
                id,
                request?.Decision,
                request?.Scope,
                request?.LineIds,
                request?.ClientContact,
                request?.Notes,
                request?.Reason,
                request?.EvidenceFileId,
                request?.Outcome,
                request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> AuthorizeMassProductionAsync(
        Guid id,
        AuthorizeMassProductionHandler handler,
        CancellationToken cancellationToken,
        OrderActionRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new AuthorizeMassProductionCommand(id, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetAuthorizationPreviewAsync(
        Guid id,
        GetAuthorizationPreviewHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetAuthorizationPreviewQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ReportProductionCompleteAsync(
        Guid id,
        ReportProductionCompleteHandler handler,
        CancellationToken cancellationToken,
        ReportProductionCompleteRequest? request = null)
    {
        if (request?.TicketId is not { } ticketId)
        {
            return ProblemDetailsMapper.ToResult(new Domain.Common.DomainError(
                "VALIDATION_FAILED",
                "Ticket id is required."));
        }

        var extraIssued = (request.ExtraIssued ?? [])
            .Select(e => new MaterialAdjustmentInput(e.MaterialRequirementId, e.Quantity, e.Notes))
            .ToList();
        var returned = (request.Returned ?? [])
            .Select(e => new MaterialAdjustmentInput(e.MaterialRequirementId, e.Quantity, e.Notes))
            .ToList();

        var result = await handler.HandleAsync(
            new ReportProductionCompleteCommand(
                ticketId,
                id,
                request.Reason,
                extraIssued,
                returned,
                request.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateSampleRequiredAsync(
        Guid id,
        UpdateSampleRequiredHandler handler,
        CancellationToken cancellationToken,
        UpdateSampleRequiredRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new UpdateSampleRequiredCommand(id, request?.SampleRequired ?? true, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> RecordDeliveryAsync(
        Guid id,
        RecordDeliveryHandler handler,
        CancellationToken cancellationToken,
        RecordDeliveryRequest? request = null)
    {
        var lines = request?.Lines?
            .Select(l => new DeliveryLineInput(l.OrderLineId, l.Quantity))
            .ToList();

        var result = await handler.HandleAsync(
            new RecordDeliveryCommand(
                id,
                lines,
                request?.ReceiverName,
                request?.ReceiverPhone,
                request?.DeliveredAt,
                request?.PhotoId,
                request?.Notes,
                request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CloseOrderAsync(
        Guid id,
        CloseOrderHandler handler,
        CancellationToken cancellationToken,
        CloseOrderRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new CloseOrderCommand(id, request?.Reason, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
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

    public sealed record StartDesignRequest(Guid? DesignerId = null, int? RowVersion = null);

    public sealed record UploadProofRequest(IReadOnlyList<Guid>? FileIds = null, int? RowVersion = null);

    public sealed record MarkProofSharedRequest(ShareChannel? Channel = null, int? RowVersion = null);

    public sealed record LogDesignDecisionRequest(
        ClientDecision? Decision = null,
        string? ClientContact = null,
        string? Notes = null,
        string? Reason = null,
        Guid? EvidenceFileId = null,
        DesignRejectOutcome? Outcome = null,
        int? RowVersion = null);

    public sealed record LogSampleDecisionRequest(
        ClientDecision? Decision = null,
        SampleChangeScope? Scope = null,
        IReadOnlyList<Guid>? LineIds = null,
        string? ClientContact = null,
        string? Notes = null,
        string? Reason = null,
        Guid? EvidenceFileId = null,
        DesignRejectOutcome? Outcome = null,
        int? RowVersion = null);

    public sealed record UpdateSampleRequiredRequest(
        bool SampleRequired = true,
        int? RowVersion = null);

    public sealed record ReportProductionCompleteRequest(
        Guid? TicketId = null,
        string? Reason = null,
        IReadOnlyList<MaterialAdjustmentRequest>? ExtraIssued = null,
        IReadOnlyList<MaterialAdjustmentRequest>? Returned = null,
        int? RowVersion = null);

    public sealed record RecordDeliveryLineRequest(
        Guid OrderLineId,
        decimal Quantity = 0m);

    public sealed record RecordDeliveryRequest(
        IReadOnlyList<RecordDeliveryLineRequest>? Lines = null,
        string? ReceiverName = null,
        string? ReceiverPhone = null,
        DateTimeOffset? DeliveredAt = null,
        Guid? PhotoId = null,
        string? Notes = null,
        int? RowVersion = null);

    public sealed record CloseOrderRequest(
        string? Reason = null,
        int? RowVersion = null);
}
