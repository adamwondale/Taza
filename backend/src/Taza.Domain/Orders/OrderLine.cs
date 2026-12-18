using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed record OrderLineInput(
    OrderLineKind Kind,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    IReadOnlyDictionary<string, decimal>? SizeBreakdown = null);

public sealed class OrderLine
{
    private Dictionary<string, decimal>? _sizeBreakdown;

    private OrderLine()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public int LineNo { get; private set; }

    public OrderLineKind Kind { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public IReadOnlyDictionary<string, decimal>? SizeBreakdown
    {
        get => _sizeBreakdown;
        private set => _sizeBreakdown = value is null
            ? null
            : new Dictionary<string, decimal>(value, StringComparer.Ordinal);
    }

    public decimal UnitPrice { get; private set; }

    public decimal LineTotal { get; private set; }

    public static decimal CalculateLineTotal(decimal quantity, decimal unitPrice) =>
        Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

    internal static Result<OrderLine> Create(Guid orderId, int lineNo, OrderLineInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Description))
        {
            return Result.Failure<OrderLine>(new DomainError(
                "VALIDATION_FAILED",
                "Order line description is required."));
        }

        if (string.IsNullOrWhiteSpace(input.Unit))
        {
            return Result.Failure<OrderLine>(new DomainError(
                "VALIDATION_FAILED",
                "Order line unit is required."));
        }

        if (input.Quantity <= 0m)
        {
            return Result.Failure<OrderLine>(new DomainError(
                "VALIDATION_FAILED",
                "Order line quantity must be greater than zero."));
        }

        if (input.UnitPrice < 0m)
        {
            return Result.Failure<OrderLine>(new DomainError(
                "VALIDATION_FAILED",
                "Order line unit price cannot be negative."));
        }

        Dictionary<string, decimal>? normalizedSizes = null;
        if (input.Kind == OrderLineKind.Garment)
        {
            if (input.SizeBreakdown is null || input.SizeBreakdown.Count == 0)
            {
                return Result.Failure<OrderLine>(new DomainError(
                    "VALIDATION_FAILED",
                    "Garment lines require a non-empty size breakdown."));
            }

            normalizedSizes = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var sum = 0m;
            foreach (var (size, qty) in input.SizeBreakdown)
            {
                if (string.IsNullOrWhiteSpace(size) || qty <= 0m)
                {
                    return Result.Failure<OrderLine>(new DomainError(
                        "VALIDATION_FAILED",
                        "Size breakdown entries must have non-empty names and positive quantities."));
                }

                var trimmedSize = size.Trim();
                if (!normalizedSizes.TryAdd(trimmedSize, qty))
                {
                    return Result.Failure<OrderLine>(new DomainError(
                        "VALIDATION_FAILED",
                        $"Duplicate size '{trimmedSize}' in size breakdown."));
                }

                sum += qty;
            }

            if (sum != input.Quantity)
            {
                return Result.Failure<OrderLine>(new DomainError(
                    "VALIDATION_FAILED",
                    "Garment size breakdown must sum to the line quantity."));
            }
        }
        else if (input.SizeBreakdown is { Count: > 0 })
        {
            return Result.Failure<OrderLine>(new DomainError(
                "VALIDATION_FAILED",
                "Only garment lines may specify a size breakdown."));
        }

        var lineTotal = CalculateLineTotal(input.Quantity, input.UnitPrice);

        return Result.Success(new OrderLine
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            LineNo = lineNo,
            Kind = input.Kind,
            Description = input.Description.Trim(),
            Quantity = input.Quantity,
            Unit = input.Unit.Trim(),
            SizeBreakdown = normalizedSizes,
            UnitPrice = input.UnitPrice,
            LineTotal = lineTotal,
        });
    }
}
