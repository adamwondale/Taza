using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Application.Features.Reports;
using Taza.Application.Features.Stock;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Reports;

[Trait("Phase", "P12")]
public sealed class ReportAccessTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public async Task PrintLead_StockBalance_OnlyStore2F()
    {
        var store2FId = Guid.CreateVersion7();
        var store6FId = Guid.CreateVersion7();
        var repo = new FakeReportRepository
        {
            StockBalances =
            [
                new StockBalanceDto(Guid.CreateVersion7(), "P-01", "Art Paper", "አርት ወረቀት", "sheet", store2FId, Location.Store2F, "2nd Floor Store", "የ2ኛ ፎቅ መጋዘን", 100m, 10m, 90m, 20m, "ok"),
                new StockBalanceDto(Guid.CreateVersion7(), "F-01", "Cotton Fabric", "ጥጥ ጨርቅ", "meter", store6FId, Location.Store6F, "6th Floor Store", "የ6ኛ ፎቅ መጋዘን", 50m, 0m, 50m, 10m, "ok"),
            ],
        };

        var user = new TestCurrentUser
        {
            Role = Role.PrintLead,
            Floor = 2,
            Permissions = PermissionMatrix.For(Role.PrintLead),
        };

        var handler = new GetReportHandler(repo, user, new FakeTimeProvider(FixedNow));
        var result = await handler.HandleAsync(new GetReportQuery("stock-balance", null, null));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("stock-balance");
        result.Value.Rows.Count.ShouldBe(1);
        result.Value.Rows[0].ShouldContain(Location.Store2F);
        result.Value.Rows[0].ShouldNotContain(Location.Store6F);
        repo.LastStockLocationCode.ShouldBe(Location.Store2F);
    }

    [Fact]
    public async Task PrintLead_SalesReport_ReturnsForbidden()
    {
        var repo = new FakeReportRepository();
        var user = TestCurrentUser.For(Role.PrintLead);
        var handler = new GetReportHandler(repo, user, new FakeTimeProvider(FixedNow));

        var result = await handler.HandleAsync(new GetReportQuery("sales-by-client", null, null));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }

    [Fact]
    public async Task UnknownReport_ReturnsNotFound()
    {
        var repo = new FakeReportRepository();
        var user = TestCurrentUser.For(Role.SecondManager);
        var handler = new GetReportHandler(repo, user, new FakeTimeProvider(FixedNow));

        var result = await handler.HandleAsync(new GetReportQuery("does-not-exist", null, null));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("NOT_FOUND");
    }
}

internal sealed class FakeReportRepository : IReportRepository
{
    public ManagerDashboardCounts DashboardCounts { get; set; } = new(new Dictionary<OrderStatus, int>(), 0, 0, 0, 0, 0, 0m);
    public FloorDashboardData FloorDashboard { get; set; } = new(2, 0, [], 0, []);
    public DesignerDashboardData DesignerDashboard { get; set; } = new(0, 0, [], []);
    public List<Order> Orders { get; set; } = [];
    public List<StockBalanceDto> StockBalances { get; set; } = [];
    public List<StockMovementDto> StockMovements { get; set; } = [];
    public List<DamageReportRowDto> DamageRows { get; set; } = [];
    public List<MaterialUsageReportRowDto> MaterialUsageRows { get; set; } = [];
    public List<PaymentReportRowDto> Payments { get; set; } = [];
    public List<ReceivableAgeingSource> Receivables { get; set; } = [];
    public Dictionary<Guid, string> ClientNames { get; set; } = [];
    public string? LastStockLocationCode { get; private set; }

    public Task<ManagerDashboardCounts> GetManagerDashboardCountsAsync(DateOnly today, CancellationToken cancellationToken = default) =>
        Task.FromResult(DashboardCounts);

    public Task<FloorDashboardData> GetFloorDashboardAsync(int floor, DateOnly today, CancellationToken cancellationToken = default) =>
        Task.FromResult(FloorDashboard);

    public Task<DesignerDashboardData> GetDesignerDashboardAsync(Guid designerId, DateOnly today, CancellationToken cancellationToken = default) =>
        Task.FromResult(DesignerDashboard);

    public Task<IReadOnlyList<Order>> ListOrdersForReportAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders);

    public Task<IReadOnlyList<Order>> ListOrdersWithHistoryAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Order>>(Orders);

    public Task<IReadOnlyList<StockBalanceDto>> ListStockBalancesForReportAsync(string? locationCode, CancellationToken cancellationToken = default)
    {
        LastStockLocationCode = locationCode;
        var items = string.IsNullOrWhiteSpace(locationCode)
            ? StockBalances
            : StockBalances.Where(x => string.Equals(x.LocationCode, locationCode, StringComparison.OrdinalIgnoreCase)).ToList();
        return Task.FromResult<IReadOnlyList<StockBalanceDto>>(items);
    }

    public Task<IReadOnlyList<StockMovementDto>> ListStockMovementsForReportAsync(string? locationCode, DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken = default)
    {
        LastStockLocationCode = locationCode;
        var items = string.IsNullOrWhiteSpace(locationCode)
            ? StockMovements
            : StockMovements.Where(x => string.Equals(x.LocationCode, locationCode, StringComparison.OrdinalIgnoreCase)).ToList();
        return Task.FromResult<IReadOnlyList<StockMovementDto>>(items);
    }

    public Task<IReadOnlyList<DamageReportRowDto>> ListDamageForReportAsync(string? locationCode, DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken = default)
    {
        LastStockLocationCode = locationCode;
        var items = string.IsNullOrWhiteSpace(locationCode)
            ? DamageRows
            : DamageRows.Where(x => string.Equals(x.LocationCode, locationCode, StringComparison.OrdinalIgnoreCase)).ToList();
        return Task.FromResult<IReadOnlyList<DamageReportRowDto>>(items);
    }

    public Task<IReadOnlyList<MaterialUsageReportRowDto>> ListMaterialUsageForReportAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MaterialUsageReportRowDto>>(MaterialUsageRows);

    public Task<IReadOnlyList<PaymentReportRowDto>> ListPaymentsForReportAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PaymentReportRowDto>>(Payments);

    public Task<IReadOnlyList<ReceivableAgeingSource>> ListReceivablesForAgeingAsync(DateOnly today, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ReceivableAgeingSource>>(Receivables);

    public Task<IReadOnlyDictionary<Guid, string>> GetClientNamesAsync(IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(ClientNames);
}
