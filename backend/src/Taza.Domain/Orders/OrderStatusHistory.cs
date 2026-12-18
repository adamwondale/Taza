namespace Taza.Domain.Orders;

public sealed class OrderStatusHistory
{
    private OrderStatusHistory()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public OrderStatus? FromStatus { get; private set; }

    public OrderStatus ToStatus { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public Guid UserId { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset At { get; private set; }

    internal static OrderStatusHistory Create(
        Guid orderId,
        OrderStatus? fromStatus,
        OrderStatus toStatus,
        string action,
        Guid userId,
        string? note,
        DateTimeOffset at) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Action = action,
            UserId = userId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            At = at,
        };
}
