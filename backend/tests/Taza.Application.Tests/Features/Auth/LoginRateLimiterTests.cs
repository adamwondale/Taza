using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Infrastructure.Auth;

namespace Taza.Application.Tests.Features.Auth;

[Trait("Phase", "P01")]
public sealed class LoginRateLimiterTests
{
    [Fact]
    public void RecordFailure_FiveFailuresAllowed_SixthIsLimitedUntil15MinutesPass()
    {
        // UT-01-22
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var limiter = new LoginRateLimiter(cache, clock);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            limiter.IsLimited("Designer1").ShouldBeFalse($"attempt {attempt} must not be limited before recording");
            limiter.RecordFailure("designer1");
        }

        limiter.IsLimited("DESIGNER1").ShouldBeTrue();
        limiter.TryGetRetryAfterSeconds("designer1").ShouldNotBeNull();
        limiter.TryGetRetryAfterSeconds("designer1")!.Value.ShouldBeGreaterThan(0);

        clock.Advance(TimeSpan.FromMinutes(15));

        limiter.IsLimited("designer1").ShouldBeFalse();
        limiter.TryGetRetryAfterSeconds("designer1").ShouldBeNull();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            limiter.RecordFailure("printop");
        }
        limiter.IsLimited("printop").ShouldBeTrue();

        limiter.ClearAll();
        limiter.IsLimited("printop").ShouldBeFalse();
    }
}
