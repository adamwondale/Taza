using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed class MaterialRequirement
{
    public const int DescriptionMaxLength = 512;
    public const int UnitMaxLength = 64;

    private readonly List<ClientMaterialReceipt> _receipts = [];

    private MaterialRequirement()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid? OrderLineId { get; private set; }

    public Guid? ItemId { get; private set; }

    public Guid? LocationId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public MaterialSource Source { get; private set; }

    public MaterialStage Stage { get; private set; }

    public decimal ReservedQty { get; private set; }

    public decimal IssuedQty { get; private set; }

    public decimal ReturnedQty { get; private set; }

    public IReadOnlyCollection<ClientMaterialReceipt> Receipts => _receipts;

    public decimal ReceivedQty => _receipts.Sum(r => r.QtyReceived);

    public bool IsFullyReceived => Source == MaterialSource.Client && ReceivedQty >= Quantity;

    public static Result<MaterialRequirement> Create(
        Guid orderId,
        Guid? orderLineId,
        Guid? itemId,
        Guid? locationId,
        string description,
        decimal quantity,
        string unit,
        MaterialSource source,
        MaterialStage stage)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<MaterialRequirement>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        var validated = ValidateSpecification(itemId, locationId, description, quantity, unit, source);
        if (!validated.IsSuccess)
        {
            return Result.Failure<MaterialRequirement>(validated.Error!);
        }

        var (normalizedDescription, normalizedUnit) = validated.Value;

        return Result.Success(new MaterialRequirement
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            OrderLineId = orderLineId,
            ItemId = itemId,
            LocationId = locationId,
            Description = normalizedDescription,
            Quantity = quantity,
            Unit = normalizedUnit,
            Source = source,
            Stage = stage,
            ReservedQty = 0m,
            IssuedQty = 0m,
            ReturnedQty = 0m,
        });
    }

    public Result UpdateSpecification(
        Guid? orderLineId,
        Guid? itemId,
        Guid? locationId,
        string description,
        decimal quantity,
        string unit,
        MaterialSource source,
        MaterialStage stage)
    {
        var validated = ValidateSpecification(itemId, locationId, description, quantity, unit, source);
        if (!validated.IsSuccess)
        {
            return Result.Failure(validated.Error!);
        }

        var (normalizedDescription, normalizedUnit) = validated.Value;

        OrderLineId = orderLineId;
        ItemId = itemId;
        LocationId = locationId;
        Description = normalizedDescription;
        Quantity = quantity;
        Unit = normalizedUnit;
        Source = source;
        Stage = stage;

        return Result.Success();
    }

    public Result ApplyReservedQty(decimal reservedQty)
    {
        if (reservedQty < 0m)
        {
            return Result.Failure(new DomainError(
                "STOCK_NEGATIVE_NOT_ALLOWED",
                "Reserved quantity cannot be negative."));
        }

        ReservedQty = reservedQty;
        return Result.Success();
    }

    public Result ApplyIssuedQty(decimal issuedQty, decimal? newReservedQty = null)
    {
        if (issuedQty < 0m)
        {
            return Result.Failure(new DomainError(
                "STOCK_NEGATIVE_NOT_ALLOWED",
                "Issued quantity cannot be negative."));
        }

        IssuedQty = issuedQty;
        if (newReservedQty.HasValue)
        {
            ReservedQty = Math.Max(0m, newReservedQty.Value);
        }

        return Result.Success();
    }

    public Result ApplyReturnedQty(decimal returnedQty)
    {
        if (returnedQty < 0m)
        {
            return Result.Failure(new DomainError(
                "STOCK_NEGATIVE_NOT_ALLOWED",
                "Returned quantity cannot be negative."));
        }

        ReturnedQty = returnedQty;
        return Result.Success();
    }

    public Result<ClientMaterialReceipt> AddReceipt(
        decimal qtyReceived,
        Guid receivedBy,
        DateTimeOffset receivedAt,
        string? conditionNote)
    {
        if (Source != MaterialSource.Client)
        {
            return Result.Failure<ClientMaterialReceipt>(new DomainError(
                "VALIDATION_FAILED",
                "Client receipts can only be recorded for client-supplied material lines."));
        }

        var receiptResult = ClientMaterialReceipt.Create(Id, qtyReceived, receivedBy, receivedAt, conditionNote);
        if (!receiptResult.IsSuccess)
        {
            return receiptResult;
        }

        _receipts.Add(receiptResult.Value);
        return receiptResult;
    }

    private static Result<(string Description, string Unit)> ValidateSpecification(
        Guid? itemId,
        Guid? locationId,
        string description,
        decimal quantity,
        string unit,
        MaterialSource source)
    {
        if (quantity <= 0m)
        {
            return Result.Failure<(string, string)>(new DomainError(
                "VALIDATION_FAILED",
                "Material quantity must be greater than zero."));
        }

        var normalizedDescription = description?.Trim() ?? string.Empty;
        if (normalizedDescription.Length == 0)
        {
            return Result.Failure<(string, string)>(new DomainError(
                "VALIDATION_FAILED",
                "Material description is required."));
        }

        if (normalizedDescription.Length > DescriptionMaxLength)
        {
            return Result.Failure<(string, string)>(new DomainError(
                "VALIDATION_FAILED",
                $"Material description must not exceed {DescriptionMaxLength} characters."));
        }

        var normalizedUnit = unit?.Trim() ?? string.Empty;
        if (normalizedUnit.Length == 0)
        {
            return Result.Failure<(string, string)>(new DomainError(
                "VALIDATION_FAILED",
                "Material unit is required."));
        }

        if (normalizedUnit.Length > UnitMaxLength)
        {
            return Result.Failure<(string, string)>(new DomainError(
                "VALIDATION_FAILED",
                $"Material unit must not exceed {UnitMaxLength} characters."));
        }

        if (source == MaterialSource.Taza && (itemId is null || itemId == Guid.Empty || locationId is null || locationId == Guid.Empty))
        {
            return Result.Failure<(string, string)>(new DomainError(
                "VALIDATION_FAILED",
                "Item and location are required for Taza-supplied materials."));
        }

        return Result.Success((normalizedDescription, normalizedUnit));
    }
}
