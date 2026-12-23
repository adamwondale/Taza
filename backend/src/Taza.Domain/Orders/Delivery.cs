using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed record DeliveryLineInput(Guid OrderLineId, decimal Quantity);

public sealed class DeliveryLine
{
    private DeliveryLine()
    {
    }

    public Guid Id { get; private set; }

    public Guid DeliveryId { get; private set; }

    public Guid OrderLineId { get; private set; }

    public decimal Quantity { get; private set; }

    internal static DeliveryLine Create(Guid deliveryId, Guid orderLineId, decimal quantity) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            DeliveryId = deliveryId,
            OrderLineId = orderLineId,
            Quantity = quantity,
        };
}

public sealed class Delivery
{
    public const int ReceiverNameMaxLength = 200;
    public const int ReceiverPhoneMaxLength = 50;
    public const int NotesMaxLength = 1024;

    private Delivery()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public string ReceiverName { get; private set; } = string.Empty;

    public string ReceiverPhone { get; private set; } = string.Empty;

    public DateTimeOffset DeliveredAt { get; private set; }

    public Guid? PhotoId { get; private set; }

    public string? Notes { get; private set; }

    public Guid RecordedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public List<DeliveryLine> Lines { get; private set; } = [];

    public static Result<Delivery> Create(
        Guid orderId,
        IReadOnlyList<DeliveryLineInput>? lines,
        string? receiverName,
        string? receiverPhone,
        DateTimeOffset deliveredAt,
        Guid? photoId,
        string? notes,
        Guid recordedByUserId,
        DateTimeOffset at)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (recordedByUserId == Guid.Empty)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                "Recorded by user id is required."));
        }

        if (string.IsNullOrWhiteSpace(receiverName) || string.IsNullOrWhiteSpace(receiverPhone))
        {
            return Result.Failure<Delivery>(new DomainError(
                "ORDER_DELIVERY_DETAILS_REQUIRED",
                "Receiver name and phone are required to record a delivery."));
        }

        var normalizedName = receiverName.Trim();
        var normalizedPhone = receiverPhone.Trim();
        if (normalizedName.Length > ReceiverNameMaxLength)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                $"Receiver name must not exceed {ReceiverNameMaxLength} characters."));
        }

        if (normalizedPhone.Length > ReceiverPhoneMaxLength)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                $"Receiver phone must not exceed {ReceiverPhoneMaxLength} characters."));
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalizedNotes is not null && normalizedNotes.Length > NotesMaxLength)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                $"Notes must not exceed {NotesMaxLength} characters."));
        }

        if (lines is null || lines.Count == 0)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                "At least one delivery line is required."));
        }

        var deliveryId = Guid.CreateVersion7();
        var builtLines = new List<DeliveryLine>(lines.Count);
        foreach (var line in lines)
        {
            if (line.OrderLineId == Guid.Empty)
            {
                return Result.Failure<Delivery>(new DomainError(
                    "VALIDATION_FAILED",
                    "Order line id is required."));
            }

            if (line.Quantity <= 0m)
            {
                return Result.Failure<Delivery>(new DomainError(
                    "VALIDATION_FAILED",
                    "Delivery quantity must be greater than zero."));
            }

            builtLines.Add(DeliveryLine.Create(deliveryId, line.OrderLineId, line.Quantity));
        }

        return Result.Success(new Delivery
        {
            Id = deliveryId,
            OrderId = orderId,
            ReceiverName = normalizedName,
            ReceiverPhone = normalizedPhone,
            DeliveredAt = deliveredAt == default ? at : deliveredAt,
            PhotoId = photoId == Guid.Empty ? null : photoId,
            Notes = normalizedNotes,
            RecordedByUserId = recordedByUserId,
            CreatedAt = at,
            Lines = builtLines,
        });
    }
}
