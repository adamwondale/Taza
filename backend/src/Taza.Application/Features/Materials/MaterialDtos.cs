namespace Taza.Application.Features.Materials;

public sealed record ClientMaterialReceiptDto(
    Guid Id,
    Guid MaterialRequirementId,
    decimal QtyReceived,
    Guid ReceivedBy,
    string? ReceivedByName,
    DateTimeOffset ReceivedAt,
    string? ConditionNote);

public sealed record MaterialRequirementDto(
    Guid Id,
    Guid OrderId,
    Guid? OrderLineId,
    Guid? ItemId,
    string? ItemCode,
    string? ItemNameEn,
    string? ItemNameAm,
    Guid? LocationId,
    string? LocationCode,
    string Description,
    decimal Quantity,
    string Unit,
    string Source,
    string Stage,
    decimal ReservedQty,
    decimal IssuedQty,
    decimal ReturnedQty,
    decimal ReceivedQty,
    bool IsFullyReceived,
    IReadOnlyList<ClientMaterialReceiptDto> Receipts);

public sealed record OrderMaterialsDto(
    Guid OrderId,
    string OrderNo,
    string MaterialStatus,
    bool IsLocked,
    IReadOnlyList<MaterialRequirementDto> Lines);
