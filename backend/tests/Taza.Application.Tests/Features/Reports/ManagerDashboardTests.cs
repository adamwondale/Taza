using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Application.Features.Dashboards;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Reports;

[Trait("Phase", "P12")]
public sealed class ManagerDashboardTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public async Task ForFirstManagerWithPricesView_IncludesReceivables()
    {
        var repo = new FakeReportRepository
        {
            DashboardCounts = new ManagerDashboardCounts(
                CountsByStatus: new Dictionary<OrderStatus, int>
                {
                    [OrderStatus.PendingReview] = 1,
                },
                OverdueCount: 0,
                AwaitingClientDecisionCount: 0,
                ReadyToAuthorizeCount: 0,
                ReadyForDeliveryCount: 0,
                StockAlertsCount: 2,
                ReceivablesTotal: 15000.50m),
        };

        var user = TestCurrentUser.For(Role.FirstManager);
        user.HasPermission(Permissions.PricesView).ShouldBeTrue();

        var handler = new GetManagerDashboardHandler(repo, user, new FakeTimeProvider(FixedNow));
        var result = await handler.HandleAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ReceivablesTotal.ShouldBe(15000.50m);
        result.Value.StockAlertsCount.ShouldBe(2);
    }

    [Fact]
    public async Task CountsByStatus_MatchOrders()
    {
        var repo = new FakeReportRepository
        {
            DashboardCounts = new ManagerDashboardCounts(
                CountsByStatus: new Dictionary<OrderStatus, int>
                {
                    [OrderStatus.PendingReview] = 1,
                    [OrderStatus.DesignInProgress] = 1,
                    [OrderStatus.ReadyForDelivery] = 1,
                },
                OverdueCount: 1,
                AwaitingClientDecisionCount: 0,
                ReadyToAuthorizeCount: 0,
                ReadyForDeliveryCount: 1,
                StockAlertsCount: 0,
                ReceivablesTotal: 500m),
        };

        var user = TestCurrentUser.For(Role.SecondManager);
        var handler = new GetManagerDashboardHandler(repo, user, new FakeTimeProvider(FixedNow));
        var result = await handler.HandleAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.CountsByStatus.Values.Sum().ShouldBe(3);
        result.Value.CountsByStatus["pendingReview"].ShouldBe(1);
        result.Value.CountsByStatus["designInProgress"].ShouldBe(1);
        result.Value.CountsByStatus["readyForDelivery"].ShouldBe(1);
        result.Value.OverdueCount.ShouldBe(1);
        result.Value.ReadyForDeliveryCount.ShouldBe(1);
    }
}
