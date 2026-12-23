using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Domain.Common;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Dashboards;

public sealed record ManagerDashboardDto(
    IReadOnlyDictionary<string, int> CountsByStatus,
    int OverdueCount,
    int AwaitingClientDecisionCount,
    int ReadyToAuthorizeCount,
    int ReadyForDeliveryCount,
    int StockAlertsCount,
    [property: PriceField] decimal ReceivablesTotal);

public sealed class GetManagerDashboardHandler(
    IReportRepository reports,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<ManagerDashboardDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ReportsOperational)
            && !currentUser.HasPermission(Permissions.ReportsFinance))
        {
            return Result.Failure<ManagerDashboardDto>(new DomainError(
                "AUTH_FORBIDDEN",
                "You do not have permission to view the manager dashboard."));
        }

        var today = timeProvider.GetAddisAbabaToday();
        var counts = await reports.GetManagerDashboardCountsAsync(today, cancellationToken);
        var byStatus = counts.CountsByStatus.ToDictionary(
            kvp => ToCamelCase(kvp.Key.ToString()),
            kvp => kvp.Value,
            StringComparer.Ordinal);

        return Result.Success(new ManagerDashboardDto(
            byStatus,
            counts.OverdueCount,
            counts.AwaitingClientDecisionCount,
            counts.ReadyToAuthorizeCount,
            counts.ReadyForDeliveryCount,
            counts.StockAlertsCount,
            currentUser.HasPermission(Permissions.PricesView) ? counts.ReceivablesTotal : 0m));
    }

    private static string ToCamelCase(string value) =>
        string.IsNullOrEmpty(value) ? value : char.ToLowerInvariant(value[0]) + value[1..];
}

public sealed class GetFloorDashboardHandler(
    IReportRepository reports,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<FloorDashboardData>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsViewOwn))
        {
            return Result.Failure<FloorDashboardData>(new DomainError(
                "AUTH_FORBIDDEN",
                "You do not have permission to view the floor dashboard."));
        }

        var floor = currentUser.Floor ?? 2;
        var today = timeProvider.GetAddisAbabaToday();
        var data = await reports.GetFloorDashboardAsync(floor, today, cancellationToken);
        return Result.Success(data);
    }
}

public sealed class GetDesignerDashboardHandler(
    IReportRepository reports,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<DesignerDashboardData>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersUploadProof) || currentUser.UserId is not { } userId)
        {
            return Result.Failure<DesignerDashboardData>(new DomainError(
                "AUTH_FORBIDDEN",
                "You do not have permission to view the designer dashboard."));
        }

        var today = timeProvider.GetAddisAbabaToday();
        var data = await reports.GetDesignerDashboardAsync(userId, today, cancellationToken);
        return Result.Success(data);
    }
}
