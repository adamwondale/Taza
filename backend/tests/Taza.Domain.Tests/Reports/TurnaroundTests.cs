using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Reports;

namespace Taza.Domain.Tests.Reports;

[Trait("Phase", "P12")]
public sealed class TurnaroundTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AverageDaysInDesign_FromStatusHistory()
    {
        // UT-12-02: two orders spending 2 and 4 days in DesignInProgress -> 3.0 average
        var order1 = Guid.CreateVersion7();
        var order2 = Guid.CreateVersion7();

        var entries = new[]
        {
            new TurnaroundEntry(order1, null, OrderStatus.PendingReview, BaseTime),
            new TurnaroundEntry(order1, OrderStatus.PendingReview, OrderStatus.DesignInProgress, BaseTime.AddDays(1)),
            new TurnaroundEntry(order1, OrderStatus.DesignInProgress, OrderStatus.ProofUploaded, BaseTime.AddDays(3)),
            new TurnaroundEntry(order2, null, OrderStatus.PendingReview, BaseTime),
            new TurnaroundEntry(order2, OrderStatus.PendingReview, OrderStatus.DesignInProgress, BaseTime.AddDays(1)),
            new TurnaroundEntry(order2, OrderStatus.DesignInProgress, OrderStatus.ProofUploaded, BaseTime.AddDays(5)),
        };

        var result = TurnaroundCalculator.CalculateAverageDaysPerPhase(entries);

        var design = result.Single(r => r.Phase == OrderStatus.DesignInProgress);
        design.SampleCount.ShouldBe(2);
        design.AverageDays.ShouldBe(3.0m);

        var pending = result.Single(r => r.Phase == OrderStatus.PendingReview);
        pending.SampleCount.ShouldBe(2);
        pending.AverageDays.ShouldBe(1.0m);
    }

    [Fact]
    public void EmptyHistory_ReturnsEmptyList()
    {
        TurnaroundCalculator.CalculateAverageDaysPerPhase(Array.Empty<TurnaroundEntry>()).ShouldBeEmpty();
    }
}
