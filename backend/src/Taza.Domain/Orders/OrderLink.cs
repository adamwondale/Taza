using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed class OrderLink
{
    private OrderLink()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid LinkedOrderId { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<OrderLink> Create(
        Guid orderId,
        Guid linkedOrderId,
        Guid createdByUserId,
        DateTimeOffset createdAt)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<OrderLink>(
                new DomainError("VALIDATION_FAILED", "Order ID is required."));
        }

        if (linkedOrderId == Guid.Empty)
        {
            return Result.Failure<OrderLink>(
                new DomainError("VALIDATION_FAILED", "Linked order ID is required."));
        }

        if (createdByUserId == Guid.Empty)
        {
            return Result.Failure<OrderLink>(
                new DomainError("VALIDATION_FAILED", "Created by user ID is required."));
        }

        if (orderId == linkedOrderId)
        {
            return Result.Failure<OrderLink>(
                new DomainError("VALIDATION_FAILED", "An order cannot be linked to itself."));
        }

        var (first, second) = orderId.CompareTo(linkedOrderId) < 0
            ? (orderId, linkedOrderId)
            : (linkedOrderId, orderId);

        return Result.Success(new OrderLink
        {
            Id = Guid.CreateVersion7(),
            OrderId = first,
            LinkedOrderId = second,
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt,
        });
    }

    public Guid GetOtherOrderId(Guid currentOrderId)
    {
        if (currentOrderId == OrderId)
        {
            return LinkedOrderId;
        }

        if (currentOrderId == LinkedOrderId)
        {
            return OrderId;
        }

        throw new ArgumentException("Order ID is not part of this link.", nameof(currentOrderId));
    }
}
