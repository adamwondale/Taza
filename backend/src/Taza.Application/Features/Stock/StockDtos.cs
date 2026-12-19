using Taza.Application.Common.Auth;
using Taza.Domain.Notifications;

namespace Taza.Application.Features.Stock;

public sealed record StockBalanceDto(
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    string Unit,
    Guid LocationId,
    string LocationCode,
    string LocationNameEn,
    string LocationNameAm,
    decimal OnHand,
    decimal Reserved,
    decimal Available,
    decimal ReorderLevel,
    string State);

public sealed record StockMovementDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    Guid LocationId,
    string LocationCode,
    string Type,
    decimal Quantity,
    [property: PriceField] decimal? UnitCost,
    Guid? OrderId,
    string? Reference,
    string? Reason,
    Guid? SupplierId,
    Guid? ApprovedBy,
    DateOnly? MovementDate,
    DateTimeOffset At);

public sealed record DamageRequestDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    Guid LocationId,
    string LocationCode,
    decimal Quantity,
    string Reason,
    Guid PhotoFileId,
    string Status,
    Guid RequestedBy,
    string? RequestedByName,
    DateTimeOffset RequestedAt,
    Guid? DecidedBy,
    string? DecidedByName,
    DateTimeOffset? DecidedAt,
    string? DecisionNote,
    Guid? MovementId);

public sealed record StockTransferDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    Guid FromLocationId,
    string FromLocationCode,
    Guid ToLocationId,
    string ToLocationCode,
    decimal Quantity,
    string Status,
    Guid OutMovementId,
    Guid? InMovementId,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    Guid? ReceivedBy,
    DateTimeOffset? ReceivedAt);

public sealed record StockCountLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    decimal SystemQty,
    decimal CountedQty,
    decimal Variance,
    string? Reason,
    Guid? AdjustmentMovementId);

public sealed record StockCountDto(
    Guid Id,
    Guid LocationId,
    string LocationCode,
    Guid CountedBy,
    DateTimeOffset At,
    IReadOnlyList<StockCountLineDto> Lines);

public sealed record NotificationDto(
    Guid Id,
    string Type,
    string Title,
    string Body,
    string? EntityType,
    Guid? EntityId,
    bool IsRead,
    DateTimeOffset CreatedAt)
{
    public static NotificationDto From(Notification notification) => new(
        notification.Id,
        notification.Type,
        notification.Title,
        notification.Body,
        notification.EntityType,
        notification.EntityId,
        notification.IsRead,
        notification.CreatedAt);
}
