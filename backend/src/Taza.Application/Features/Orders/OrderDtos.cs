using Taza.Application.Common.Auth;
using Taza.Application.Features.Files;
using Taza.Application.Features.Tickets;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Features.Orders;

public sealed record OrderLineDto(
    Guid Id,
    int LineNo,
    OrderLineKind Kind,
    string Description,
    decimal Quantity,
    string Unit,
    IReadOnlyDictionary<string, decimal>? SizeBreakdown,
    [property: PriceField] decimal UnitPrice,
    [property: PriceField] decimal LineTotal,
    decimal DeliveredQty = 0m);

public sealed record DeliveryLineDto(
    Guid Id,
    Guid OrderLineId,
    int LineNo,
    string Description,
    decimal Quantity,
    string Unit);

public sealed record DeliveryDto(
    Guid Id,
    Guid OrderId,
    string ReceiverName,
    string ReceiverPhone,
    DateTimeOffset DeliveredAt,
    Guid? PhotoId,
    StoredFileSummaryDto? Photo,
    string? Notes,
    Guid RecordedByUserId,
    string RecordedByName,
    DateTimeOffset CreatedAt,
    IReadOnlyList<DeliveryLineDto> Lines);

public sealed record OrderStatusHistoryDto(
    Guid Id,
    OrderStatus? FromStatus,
    OrderStatus ToStatus,
    string Action,
    Guid UserId,
    string ActorName,
    string? Note,
    DateTimeOffset At);

public sealed record ProofDto(
    Guid Id,
    int Version,
    Guid UploadedBy,
    string UploadedByName,
    IReadOnlyList<StoredFileSummaryDto> Files,
    bool IsApproved,
    DateTimeOffset CreatedAt);

public sealed record ApprovalLogDto(
    Guid Id,
    ApprovalGate Gate,
    Guid? ProofId,
    ShareChannel? SharedChannel,
    DateTimeOffset? SharedAt,
    ClientDecision? Decision,
    string? ClientContact,
    string? Notes,
    Guid? EvidenceFileId,
    StoredFileSummaryDto? EvidenceFile,
    Guid UserId,
    string ActorName,
    DateTimeOffset At);

public sealed record BlockedActionDto(string Action, string Code);

public sealed record AuthorizationPreviewLineDto(
    Guid MaterialRequirementId,
    Guid? OrderLineId,
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    Guid LocationId,
    string LocationCode,
    string Unit,
    decimal QuantityToDeduct,
    decimal OnHandQty,
    decimal ReservedQty);

public sealed record AuthorizationPreviewTicketDto(
    Guid OrderLineId,
    string Description,
    int Floor,
    decimal TargetQty,
    string Unit);

public sealed record AuthorizationPreviewDto(
    Guid OrderId,
    string OrderNo,
    string MaterialStatus,
    bool CanAuthorize,
    IReadOnlyList<string> BlockingCodes,
    IReadOnlyList<AuthorizationPreviewLineDto> MaterialLines,
    IReadOnlyList<AuthorizationPreviewTicketDto> TicketsToCreate);

public sealed record DesignQueueItemDto(
    Guid Id,
    string OrderNo,
    string Title,
    string ClientName,
    OrderCategory Category,
    DateOnly Deadline,
    OrderPriority Priority,
    int DesignRevisions,
    string? LatestRevisionNotes,
    Guid? AssignedDesignerId,
    string? AssignedDesignerName);

public sealed record OrderDto(
    Guid Id,
    string OrderNo,
    Guid ClientId,
    string ClientName,
    OrderCategory Category,
    string Title,
    DateOnly Deadline,
    OrderPriority Priority,
    OrderStatus Status,
    OrderStatus? PreviousStatus,
    MaterialStatus MaterialStatus,
    PaymentTerms PaymentTerms,
    int DepositPercent,
    DepositGate DepositGate,
    PaymentStatus PaymentStatus,
    bool SampleRequired,
    bool IsOverdue,
    [property: PriceField] decimal Subtotal,
    [property: PriceField] decimal Discount,
    [property: PriceField] decimal TotalAmount,
    int RowVersion,
    DateTimeOffset CreatedAt);

public sealed record OrderDetailDto(
    Guid Id,
    string OrderNo,
    Guid ClientId,
    string ClientName,
    OrderCategory Category,
    string Title,
    OrderSpecificationsDto Specifications,
    DateOnly Deadline,
    OrderPriority Priority,
    OrderStatus Status,
    OrderStatus? PreviousStatus,
    MaterialStatus MaterialStatus,
    PaymentTerms PaymentTerms,
    int DepositPercent,
    DepositGate DepositGate,
    PaymentStatus PaymentStatus,
    bool SampleRequired,
    int DesignRevisions,
    int SampleRevisions,
    Guid? AssignedDesignerId,
    string? AssignedDesignerName,
    bool IsOverdue,
    [property: PriceField] decimal Subtotal,
    [property: PriceField] decimal Discount,
    [property: PriceField] decimal TotalAmount,
    int RowVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderLineDto> Lines,
    IReadOnlyList<OrderStatusHistoryDto> History,
    IReadOnlyList<ProofDto> Proofs,
    IReadOnlyList<ApprovalLogDto> ApprovalLogs,
    IReadOnlyList<string> AllowedActions,
    IReadOnlyList<BlockedActionDto> BlockedActions,
    IReadOnlyList<TicketSummaryDto>? SampleTickets = null,
    IReadOnlyList<DeliveryDto>? Deliveries = null,
    IReadOnlyList<LinkedOrderSummaryDto>? LinkedOrders = null);

public static class OrderDtoMapper
{
    public static OrderDto ToDto(Order order, string clientName, DateOnly today) =>
        new(
            order.Id,
            order.OrderNo,
            order.ClientId,
            clientName,
            order.Category,
            order.Title,
            order.Deadline,
            order.Priority,
            order.Status,
            order.PreviousStatus,
            order.MaterialStatus,
            order.PaymentTerms,
            order.DepositPercent,
            order.DepositGate,
            order.PaymentStatus,
            order.SampleRequired,
            order.IsOverdue(today),
            order.Subtotal,
            order.Discount,
            order.TotalAmount,
            order.RowVersion,
            order.CreatedAt);

    public static OrderDetailDto ToDetailDto(
        Order order,
        string clientName,
        IReadOnlyDictionary<Guid, string> actorNames,
        Role? role,
        DateOnly today) =>
        ToDetailDto(order, clientName, actorNames, role, today, currentUserId: null, depositPolicy: null, filesById: null);

    public static OrderDetailDto ToDetailDto(
        Order order,
        string clientName,
        IReadOnlyDictionary<Guid, string> actorNames,
        Role? role,
        DateOnly today,
        Guid? currentUserId = null,
        IDepositPolicy? depositPolicy = null,
        IReadOnlyDictionary<Guid, StoredFileSummaryDto>? filesById = null,
        IReadOnlyList<TicketSummaryDto>? sampleTickets = null,
        bool? depositSatisfied = null,
        IReadOnlyList<LinkedOrderSummaryDto>? linkedOrders = null)
    {
        var actions = role is { } currentRole
            ? depositSatisfied is { } satisfied
                ? OrderStateMachine.Actions(order, currentRole, currentUserId, satisfied)
                : OrderStateMachine.Actions(order, currentRole, currentUserId, depositPolicy)
            : new OrderActionsResult([], []);

        var linesById = order.Lines.ToDictionary(l => l.Id);
        var lines = order.Lines
            .OrderBy(l => l.LineNo)
            .Select(l => new OrderLineDto(
                l.Id,
                l.LineNo,
                l.Kind,
                l.Description,
                l.Quantity,
                l.Unit,
                l.SizeBreakdown,
                l.UnitPrice,
                l.LineTotal,
                order.GetDeliveredQtyForLine(l.Id)))
            .ToList();

        var deliveries = order.Deliveries
            .OrderBy(d => d.DeliveredAt)
            .ThenBy(d => d.CreatedAt)
            .Select(d => new DeliveryDto(
                d.Id,
                d.OrderId,
                d.ReceiverName,
                d.ReceiverPhone,
                d.DeliveredAt,
                d.PhotoId,
                d.PhotoId is { } photoId && filesById is not null && filesById.TryGetValue(photoId, out var photoFile)
                    ? photoFile
                    : null,
                d.Notes,
                d.RecordedByUserId,
                ResolveActorName(actorNames, d.RecordedByUserId),
                d.CreatedAt,
                d.Lines
                    .Select(dl =>
                    {
                        linesById.TryGetValue(dl.OrderLineId, out var orderLine);
                        return new DeliveryLineDto(
                            dl.Id,
                            dl.OrderLineId,
                            orderLine?.LineNo ?? 0,
                            orderLine?.Description ?? string.Empty,
                            dl.Quantity,
                            orderLine?.Unit ?? string.Empty);
                    })
                    .OrderBy(dl => dl.LineNo)
                    .ToList()))
            .ToList();

        var history = order.History
            .OrderBy(h => h.At)
            .Select(h => new OrderStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.ToStatus,
                h.Action,
                h.UserId,
                ResolveActorName(actorNames, h.UserId),
                h.Note,
                h.At))
            .ToList();

        var proofs = order.Proofs
            .OrderBy(p => p.Version)
            .Select(p => new ProofDto(
                p.Id,
                p.Version,
                p.UploadedBy,
                ResolveActorName(actorNames, p.UploadedBy),
                p.FileIds
                    .Select(id => filesById is not null && filesById.TryGetValue(id, out var summary)
                        ? summary
                        : new StoredFileSummaryDto(id, id.ToString(), "application/octet-stream", 0, false))
                    .ToList(),
                p.IsApproved,
                p.CreatedAt))
            .ToList();

        var approvalLogs = order.ApprovalLogs
            .OrderBy(a => a.At)
            .Select(a => new ApprovalLogDto(
                a.Id,
                a.Gate,
                a.ProofId,
                a.SharedChannel,
                a.SharedAt,
                a.Decision,
                a.ClientContact,
                a.Notes,
                a.EvidenceFileId,
                a.EvidenceFileId is { } evId && filesById is not null && filesById.TryGetValue(evId, out var evFile)
                    ? evFile
                    : null,
                a.UserId,
                ResolveActorName(actorNames, a.UserId),
                a.At))
            .ToList();

        var assignedDesignerName = order.AssignedDesignerId is { } designerId
            ? ResolveActorName(actorNames, designerId)
            : null;

        return new OrderDetailDto(
            order.Id,
            order.OrderNo,
            order.ClientId,
            clientName,
            order.Category,
            order.Title,
            OrderSpecificationsDto.From(order.Specifications),
            order.Deadline,
            order.Priority,
            order.Status,
            order.PreviousStatus,
            order.MaterialStatus,
            order.PaymentTerms,
            order.DepositPercent,
            order.DepositGate,
            order.PaymentStatus,
            order.SampleRequired,
            order.DesignRevisions,
            order.SampleRevisions,
            order.AssignedDesignerId,
            assignedDesignerName,
            order.IsOverdue(today),
            order.Subtotal,
            order.Discount,
            order.TotalAmount,
            order.RowVersion,
            order.CreatedAt,
            lines,
            history,
            proofs,
            approvalLogs,
            actions.AllowedActions,
            actions.BlockedActions.Select(b => new BlockedActionDto(b.Action, b.Code)).ToList(),
            sampleTickets,
            deliveries,
            linkedOrders);
    }

    public static DesignQueueItemDto ToDesignQueueItemDto(
        Order order,
        string clientName,
        IReadOnlyDictionary<Guid, string> actorNames)
    {
        var latestRevisionNotes = order.ApprovalLogs
            .Where(a => a.Gate == ApprovalGate.Design && a.Decision == ClientDecision.ChangesRequested)
            .OrderByDescending(a => a.At)
            .Select(a => a.Notes)
            .FirstOrDefault();

        var assignedDesignerName = order.AssignedDesignerId is { } designerId
            ? ResolveActorName(actorNames, designerId)
            : null;

        return new DesignQueueItemDto(
            order.Id,
            order.OrderNo,
            order.Title,
            clientName,
            order.Category,
            order.Deadline,
            order.Priority,
            order.DesignRevisions,
            latestRevisionNotes,
            order.AssignedDesignerId,
            assignedDesignerName);
    }

    private static string ResolveActorName(IReadOnlyDictionary<Guid, string> actorNames, Guid userId) =>
        actorNames.TryGetValue(userId, out var name) ? name : userId.ToString();
}
