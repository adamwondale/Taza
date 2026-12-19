using Shouldly;
using Taza.Domain.Inventory;

namespace Taza.Domain.Tests.Inventory;

[Trait("Phase", "P05")]
public sealed class StockStateTests
{
    [Fact]
    public void State_AvailableAtReorderLevel_IsLow()
    {
        // UT-05-08
        StockStateCalculator.Compute(available: 200m, reorderLevel: 200m).ShouldBe(StockState.Low);
    }

    [Fact]
    public void State_AvailableZero_IsOut()
    {
        // UT-05-09
        StockStateCalculator.Compute(available: 0m, reorderLevel: 200m).ShouldBe(StockState.Out);
    }

    [Fact]
    public void State_AboveReorder_IsOk()
    {
        // UT-05-10
        StockStateCalculator.Compute(available: 201m, reorderLevel: 200m).ShouldBe(StockState.Ok);
    }
}
