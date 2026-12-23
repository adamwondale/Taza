using Shouldly;
using Taza.Domain.Reports;

namespace Taza.Domain.Tests.Reports;

[Trait("Phase", "P12")]
public sealed class MaterialUsageReportTests
{
    [Fact]
    public void PlannedVsActual_PerOrder()
    {
        // UT-12-04: planned 1000, net 970 (issued 1000 - returned 30) -> variance -30
        var orderId = Guid.CreateVersion7();
        var itemId = Guid.CreateVersion7();

        var inputs = new[]
        {
            new MaterialUsageInput(
                OrderId: orderId,
                OrderNo: "TZ-2026-00001",
                ItemId: itemId,
                Description: "Paper A4 80gsm",
                Unit: "sheet",
                PlannedQty: 1000m,
                IssuedQty: 1000m,
                ReturnedQty: 30m),
        };

        var rows = MaterialUsageReportCalculator.Compute(inputs);

        rows.Count.ShouldBe(1);
        rows[0].PlannedQty.ShouldBe(1000m);
        rows[0].NetActualQty.ShouldBe(970m);
        rows[0].VarianceQty.ShouldBe(-30m);
    }
}
