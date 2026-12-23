using Taza.Application.Features.Stock;
using Taza.Domain.Billing;
using Taza.Domain.Orders;

namespace Taza.Application.Common.Interfaces;

public sealed record ManagerDashboardCounts(
    IReadOnlyDictionary<OrderStatus, int> CountsByStatus,
    int OverdueCount,
    int AwaitingClientDecisionCount,
    int ReadyToAuthorizeCount,
    int ReadyForDeliveryCount,
    int StockAlertsCount,
    decimal ReceivablesTotal);

public sealed record FloorTicketSummaryDto(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    string OrderTitle,
    string Type,
    string Status,
    DateOnly Deadline,
    decimal TargetQty,
    string? PauseReason);

public sealed record FloorStoreAlertDto(
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    string LocationCode,
    decimal AvailableQty,
    decimal ReorderLevel,
    string State);

public sealed record FloorDashboardData(
    int Floor,
    int OpenTicketsCount,
    IReadOnlyList<FloorTicketSummaryDto> Tickets,
    int PausedTicketsCount,
    IReadOnlyList<FloorStoreAlertDto> StoreAlerts);

public sealed record DesignerQueueSummaryDto(
    Guid OrderId,
    string OrderNo,
    string Title,
    string ClientName,
    DateOnly Deadline,
    string Priority,
    int DesignRevisions,
    string? LatestRevisionNotes);

public sealed record DesignerDashboardData(
    int MyQueueCount,
    int RevisionRequestsCount,
    IReadOnlyList<DesignerQueueSummaryDto> Queue,
    IReadOnlyList<DesignerQueueSummaryDto> RevisionRequests);

public sealed record DamageReportRowDto(
    Guid Id,
    string ItemCode,
    string ItemNameEn,
    string ItemNameAm,
    string LocationCode,
    decimal Quantity,
    string Reason,
    string Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? DecidedAt);

public sealed record MaterialUsageReportRowDto(
    Guid OrderId,
    string OrderNo,
    Guid ItemId,
    string ItemCode,
    string ItemNameEn,
    string Unit,
    decimal PlannedQty,
    decimal IssuedQty,
    decimal ReturnedQty);

public sealed record PaymentReportRowDto(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    PaymentMethod Method,
    decimal Amount,
    bool IsReversal,
    DateTimeOffset CreatedAt);

public sealed record ReceivableAgeingSource(
    Guid OrderId,
    string OrderNo,
    Guid ClientId,
    string ClientName,
    DateOnly DueDate,
    decimal BalanceDue);

public interface IReportRepository
{
    Task<ManagerDashboardCounts> GetManagerDashboardCountsAsync(DateOnly today, CancellationToken cancellationToken = default);

    Task<FloorDashboardData> GetFloorDashboardAsync(int floor, DateOnly today, CancellationToken cancellationToken = default);

    Task<DesignerDashboardData> GetDesignerDashboardAsync(Guid designerId, DateOnly today, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> ListOrdersForReportAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> ListOrdersWithHistoryAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockBalanceDto>> ListStockBalancesForReportAsync(string? locationCode, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockMovementDto>> ListStockMovementsForReportAsync(
        string? locationCode,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DamageReportRowDto>> ListDamageForReportAsync(
        string? locationCode,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaterialUsageReportRowDto>> ListMaterialUsageForReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentReportRowDto>> ListPaymentsForReportAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReceivableAgeingSource>> ListReceivablesForAgeingAsync(
        DateOnly today,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetClientNamesAsync(
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default);
}
