using Taza.Domain.Orders;

namespace Taza.Application.Features.Materials;

public sealed record GetOrderMaterialsQuery(Guid OrderId);

public sealed record MaterialLineInput(
    Guid? Id,
    Guid? OrderLineId,
    Guid? ItemId,
    string Description,
    decimal Quantity,
    string Unit,
    MaterialSource Source,
    MaterialStage Stage);

public sealed record ReplaceOrderMaterialsCommand(
    Guid OrderId,
    IReadOnlyList<MaterialLineInput> Lines);

public sealed record RecordClientReceiptCommand(
    Guid OrderId,
    Guid LineId,
    decimal QtyReceived,
    string? ConditionNote);

public sealed record GetOrderMaterialUsageQuery(Guid OrderId);

public sealed record MaterialAdjustmentInput(
    Guid MaterialRequirementId,
    decimal Quantity,
    string? Notes = null);
