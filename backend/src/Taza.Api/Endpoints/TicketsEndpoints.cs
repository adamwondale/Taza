using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Tickets;
using Taza.Domain.Orders;

namespace Taza.Api.Endpoints;

public static class TicketsEndpoints
{
    public static IEndpointRouteBuilder MapTicketsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tickets");

        group.MapGet("", ListAsync)
            .RequireAuthorization(Permissions.TicketsViewOwn)
            .WithName("ListTickets")
            .Produces<IReadOnlyList<TicketDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/operators", ListOperatorsAsync)
            .RequireAuthorization(Permissions.TicketsAssign)
            .WithName("ListTicketOperators")
            .Produces<IReadOnlyList<TicketUserDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", GetAsync)
            .RequireAuthorization(Permissions.TicketsViewOwn)
            .WithName("GetTicket")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/assign", AssignAsync)
            .RequireAuthorization(Permissions.TicketsAssign)
            .WithName("AssignTicket")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/status", ChangeStatusAsync)
            .RequireAuthorization(Permissions.TicketsUpdateOwn)
            .WithName("ChangeTicketStatus")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/photos", AddPhotosAsync)
            .RequireAuthorization(Permissions.TicketsUpdateOwn)
            .WithName("AddTicketPhotos")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/mark-sample-ready", MarkSampleReadyAsync)
            .RequireAuthorization(Permissions.TicketsUpdateOwn)
            .WithName("MarkSampleReady")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/outputs", LogOutputAsync)
            .RequireAuthorization(Permissions.TicketsReportOutput)
            .WithName("LogProductionOutput")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/complete", CompleteAsync)
            .RequireAuthorization(Permissions.TicketsComplete)
            .WithName("CompleteProductionTicket")
            .Produces<TicketDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListTicketsHandler handler,
        CancellationToken cancellationToken,
        string? floor = null,
        ProductionTicketStatus? status = null)
    {
        int? parsedFloor = int.TryParse(floor, out var f) ? f : null;
        var result = await handler.HandleAsync(new ListTicketsQuery(parsedFloor, status), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ListOperatorsAsync(
        ListTicketOperatorsHandler handler,
        CancellationToken cancellationToken,
        string? floor = null)
    {
        int? parsedFloor = int.TryParse(floor, out var f) ? f : null;
        var result = await handler.HandleAsync(new ListTicketOperatorsQuery(parsedFloor), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetAsync(
        Guid id,
        GetTicketHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetTicketQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> AssignAsync(
        Guid id,
        AssignTicketHandler handler,
        CancellationToken cancellationToken,
        AssignTicketRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new AssignTicketCommand(id, request?.UserIds, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ChangeStatusAsync(
        Guid id,
        ChangeTicketStatusHandler handler,
        CancellationToken cancellationToken,
        ChangeTicketStatusRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new ChangeTicketStatusCommand(id, request?.Status, request?.PauseReason, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> AddPhotosAsync(
        Guid id,
        AddTicketPhotosHandler handler,
        CancellationToken cancellationToken,
        AddTicketPhotosRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new AddTicketPhotosCommand(id, request?.FileIds, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> MarkSampleReadyAsync(
        Guid id,
        MarkSampleReadyHandler handler,
        CancellationToken cancellationToken,
        MarkSampleReadyRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new MarkSampleReadyCommand(id, request?.PhotoFileIds, request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> LogOutputAsync(
        Guid id,
        LogProductionOutputHandler handler,
        CancellationToken cancellationToken,
        LogProductionOutputRequest? request = null)
    {
        var result = await handler.HandleAsync(
            new LogProductionOutputCommand(
                id,
                request?.Date,
                request?.GoodQty ?? 0m,
                request?.WasteQty ?? 0m,
                request?.Size,
                request?.Notes),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CompleteAsync(
        Guid id,
        ReportProductionCompleteHandler handler,
        CancellationToken cancellationToken,
        CompleteTicketRequest? request = null)
    {
        var extraIssued = (request?.ExtraIssued ?? [])
            .Select(e => new MaterialAdjustmentInput(e.MaterialRequirementId, e.Quantity, e.Notes))
            .ToList();
        var returned = (request?.Returned ?? [])
            .Select(e => new MaterialAdjustmentInput(e.MaterialRequirementId, e.Quantity, e.Notes))
            .ToList();

        var result = await handler.HandleAsync(
            new ReportProductionCompleteCommand(
                id,
                OrderId: null,
                request?.Reason,
                extraIssued,
                returned,
                request?.RowVersion),
            cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record AssignTicketRequest(IReadOnlyList<Guid>? UserIds = null, int? RowVersion = null);

    public sealed record ChangeTicketStatusRequest(
        ProductionTicketStatus? Status = null,
        string? PauseReason = null,
        int? RowVersion = null);

    public sealed record AddTicketPhotosRequest(IReadOnlyList<Guid>? FileIds = null, int? RowVersion = null);

    public sealed record MarkSampleReadyRequest(IReadOnlyList<Guid>? PhotoFileIds = null, int? RowVersion = null);

    public sealed record LogProductionOutputRequest(
        DateOnly? Date = null,
        decimal GoodQty = 0m,
        decimal WasteQty = 0m,
        string? Size = null,
        string? Notes = null);

    public sealed record CompleteTicketRequest(
        string? Reason = null,
        IReadOnlyList<MaterialAdjustmentRequest>? ExtraIssued = null,
        IReadOnlyList<MaterialAdjustmentRequest>? Returned = null,
        int? RowVersion = null);
}
