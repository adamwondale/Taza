using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P03")]
public sealed class OrderNumberGeneratorTests
{
    [Fact]
    public async Task Next_FormatsYearAndFiveDigitSequence()
    {
        // UT-03-20
        var sequence = new FakeOrderYearSequence { NextValue = 7 };
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero));
        var generator = new OrderNumberGenerator(sequence, timeProvider);

        var orderNo = await generator.NextAsync();

        orderNo.ShouldBe("TZ-2026-00007");
        sequence.LastYear.ShouldBe(2026);
    }
}
