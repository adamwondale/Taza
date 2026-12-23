using Shouldly;
using Taza.Domain.Notifications;

namespace Taza.Domain.Tests.Notifications;

public sealed class TelegramLinkTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    private sealed class TestTimeProvider(DateTimeOffset startUtc) : TimeProvider
    {
        private DateTimeOffset _now = startUtc;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void StartWithValidToken_StoresChatId()
    {
        // UT-11-10
        var clock = new TestTimeProvider(BaseTime);
        var userId = Guid.CreateVersion7();
        var rawToken = "one-time-token-abc";
        var hash = TelegramLinkToken.HashToken(rawToken);
        var token = TelegramLinkToken.Create(userId, hash, clock.GetUtcNow());

        token.TokenHash.ShouldBe(hash);
        token.TokenHash.ShouldNotBe(rawToken);
        token.ExpiresAt.ShouldBe(BaseTime.AddMinutes(15));
        token.ConsumedAt.ShouldBeNull();

        clock.Advance(TimeSpan.FromMinutes(10));
        token.CanConsume(clock.GetUtcNow()).ShouldBeTrue();
        token.TryConsume(clock.GetUtcNow()).ShouldBeTrue();
        token.ConsumedAt.ShouldBe(BaseTime.AddMinutes(10));

        // Reuse must fail
        token.CanConsume(clock.GetUtcNow()).ShouldBeFalse();
        token.TryConsume(clock.GetUtcNow()).ShouldBeFalse();
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void StartWithExpiredToken_Rejected()
    {
        // UT-11-11
        var clock = new TestTimeProvider(BaseTime);
        var token = TelegramLinkToken.Create(
            Guid.CreateVersion7(),
            TelegramLinkToken.HashToken("expired-token"),
            clock.GetUtcNow());

        clock.Advance(TimeSpan.FromMinutes(16));
        token.CanConsume(clock.GetUtcNow()).ShouldBeFalse();
        token.TryConsume(clock.GetUtcNow()).ShouldBeFalse();
        token.ConsumedAt.ShouldBeNull();
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void Revoke_PreventsLaterConsumption()
    {
        var clock = new TestTimeProvider(BaseTime);
        var token = TelegramLinkToken.Create(
            Guid.CreateVersion7(),
            TelegramLinkToken.HashToken("revoked-token"),
            clock.GetUtcNow());

        clock.Advance(TimeSpan.FromMinutes(2));
        token.Revoke(clock.GetUtcNow());

        token.ConsumedAt.ShouldBe(BaseTime.AddMinutes(2));
        token.TryConsume(clock.GetUtcNow().AddMinutes(1)).ShouldBeFalse();
    }
}
