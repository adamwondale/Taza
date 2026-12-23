using Shouldly;
using Taza.Domain.Reports;

namespace Taza.Domain.Tests.Reports;

[Trait("Phase", "P12")]
public sealed class AgeingTests
{
    [Theory]
    [InlineData(-5, ReceivablesAgeing.Bucket0To30)]
    [InlineData(0, ReceivablesAgeing.Bucket0To30)]
    [InlineData(30, ReceivablesAgeing.Bucket0To30)]
    [InlineData(31, ReceivablesAgeing.Bucket31To60)]
    [InlineData(60, ReceivablesAgeing.Bucket31To60)]
    [InlineData(61, ReceivablesAgeing.Bucket61To90)]
    [InlineData(90, ReceivablesAgeing.Bucket61To90)]
    [InlineData(91, ReceivablesAgeing.Bucket90Plus)]
    [InlineData(250, ReceivablesAgeing.Bucket90Plus)]
    public void Bucket_Boundaries(int daysPastDue, string expectedBucket)
    {
        // UT-12-01
        ReceivablesAgeing.BucketForDays(daysPastDue).ShouldBe(expectedBucket);
    }

    [Fact]
    public void Summarize_ReturnsAllBucketsInOrder_AndSkipsNonPositiveBalances()
    {
        var today = new DateOnly(2026, 12, 23);
        var rows = new[]
        {
            new ReceivableAgeingInput(Guid.CreateVersion7(), today.AddDays(-10), 100m),
            new ReceivableAgeingInput(Guid.CreateVersion7(), today.AddDays(-45), 250m),
            new ReceivableAgeingInput(Guid.CreateVersion7(), today.AddDays(-70), 0m),
            new ReceivableAgeingInput(Guid.CreateVersion7(), today.AddDays(-95), 400m),
            new ReceivableAgeingInput(Guid.CreateVersion7(), today.AddDays(5), 50m),
        };

        var summary = ReceivablesAgeing.Summarize(rows, today);

        summary.Select(s => s.Bucket).ShouldBe(
        [
            ReceivablesAgeing.Bucket0To30,
            ReceivablesAgeing.Bucket31To60,
            ReceivablesAgeing.Bucket61To90,
            ReceivablesAgeing.Bucket90Plus,
        ]);

        summary[0].ShouldBe(new AgeingBucketSummary(ReceivablesAgeing.Bucket0To30, 2, 150m));
        summary[1].ShouldBe(new AgeingBucketSummary(ReceivablesAgeing.Bucket31To60, 1, 250m));
        summary[2].ShouldBe(new AgeingBucketSummary(ReceivablesAgeing.Bucket61To90, 0, 0m));
        summary[3].ShouldBe(new AgeingBucketSummary(ReceivablesAgeing.Bucket90Plus, 1, 400m));
    }
}
