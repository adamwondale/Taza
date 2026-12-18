using Taza.Application.Common.Auth;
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
    [property: PriceField] decimal LineTotal);

public sealed record OrderStatusHistoryDto(
    Guid Id,
    OrderStatus? FromStatus,
    OrderStatus ToStatus,
    string Action,
    Guid UserId,
    string ActorName,
    string? Note,
    DateTimeOffset At);

public sealed record BlockedActionDto(string Action, string Code);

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
    bool IsOverdue,
    [property: PriceField] decimal Subtotal,
    [property: PriceField] decimal Discount,
    [property: PriceField] decimal TotalAmount,
    int RowVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderLineDto> Lines,
    IReadOnlyList<OrderStatusHistoryDto> History,
    IReadOnlyList<string> AllowedActions,
    IReadOnlyList<BlockedActionDto> BlockedActions);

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
        DateOnly today)
    {
        var actions = role is { } currentRole
            ? OrderStateMachine.Actions(order, currentRole)
            : new OrderActionsResult([], []);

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
                l.LineTotal))
            .ToList();

        var history = order.History
            .OrderBy(h => h.At)
            .Select(h => new OrderStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.ToStatus,
                h.Action,
                h.UserId,
                actorNames.TryGetValue(h.UserId, out var actorName) ? actorName : h.UserId.ToString(),
                h.Note,
                h.At))
            .ToList();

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
            order.IsOverdue(today),
            order.Subtotal,
            order.Discount,
            order.TotalAmount,
            order.RowVersion,
            order.CreatedAt,
            lines,
            history,
            actions.AllowedActions,
            actions.BlockedActions.Select(b => new BlockedActionDto(b.Action, b.Code)).ToList());
    }
}
