namespace Taza.Application.Features.Stock;

public sealed record ListStockBalancesQuery(
    string? Location = null,
    string? Item = null,
    string? State = null);

public sealed record StockInCommand(
    Guid ItemId,
    string LocationCode,
    decimal Quantity,
    decimal? UnitCost = null,
    Guid? SupplierId = null,
    string? Reference = null,
    DateOnly? Date = null);

public sealed record ListStockMovementsQuery(
    Guid? ItemId = null,
    string? Location = null,
    DateOnly? From = null,
    DateOnly? To = null);

public sealed record CreateDamageRequestCommand(
    Guid ItemId,
    string LocationCode,
    decimal Quantity,
    string Reason,
    Guid PhotoFileId);

public sealed record DecideDamageRequestCommand(
    Guid Id,
    string Decision,
    string? Note = null);

public sealed record ListDamageRequestsQuery(
    string? Status = null,
    string? Location = null);

public sealed record CreateTransferCommand(
    Guid ItemId,
    string From,
    string To,
    decimal Quantity);

public sealed record ReceiveTransferCommand(Guid Id);

public sealed record ListTransfersQuery(
    string? Status = null,
    string? Location = null);

public sealed record StockCountLineInput(
    Guid ItemId,
    decimal CountedQty,
    string? Reason = null);

public sealed record SubmitStockCountCommand(
    string LocationCode,
    IReadOnlyList<StockCountLineInput> Lines);

public sealed record GetStockCountQuery(Guid Id);
