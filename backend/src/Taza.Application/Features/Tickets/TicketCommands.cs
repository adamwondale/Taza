using Taza.Application.Features.Materials;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Tickets;

public sealed record ListTicketsQuery(
    int? Floor = null,
    ProductionTicketStatus? Status = null);

public sealed record ListTicketOperatorsQuery(int? Floor = null);

public sealed record GetTicketQuery(Guid Id);

public sealed record AssignTicketCommand(
    Guid Id,
    IReadOnlyList<Guid>? UserIds = null,
    int? RowVersion = null);

public sealed record ChangeTicketStatusCommand(
    Guid Id,
    ProductionTicketStatus? Status = null,
    string? PauseReason = null,
    int? RowVersion = null);

public sealed record AddTicketPhotosCommand(
    Guid Id,
    IReadOnlyList<Guid>? FileIds = null,
    int? RowVersion = null);

public sealed record MarkSampleReadyCommand(
    Guid Id,
    IReadOnlyList<Guid>? PhotoFileIds = null,
    int? RowVersion = null);

public sealed record LogProductionOutputCommand(
    Guid Id,
    DateOnly? Date = null,
    decimal GoodQty = 0m,
    decimal WasteQty = 0m,
    string? Size = null,
    string? Notes = null);

public sealed record ReportProductionCompleteCommand(
    Guid TicketId,
    Guid? OrderId = null,
    string? Reason = null,
    IReadOnlyList<MaterialAdjustmentInput>? ExtraIssued = null,
    IReadOnlyList<MaterialAdjustmentInput>? Returned = null,
    int? RowVersion = null);
