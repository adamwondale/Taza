using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Auth;
using Taza.Application.Tests.TestSupport;

namespace Taza.Application.Tests.Features.Auth;

[Trait("Phase", "P01")]
public sealed class RefreshHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Refresh_ValidTokenRotatesAndRejectsSecondUse()
    {
        var user = UserRecordFactory.Create();
        var refreshTokens = new FakeRefreshTokenRepository { ActiveToken = TokenFor(user, user.SecurityStamp) };
        var handler = CreateHandler(user, refreshTokens);

        var result = await handler.HandleAsync(new RefreshCommand("original"));
        var replay = await handler.HandleAsync(new RefreshCommand("original"));

        result.IsSuccess.ShouldBeTrue();
        result.Value.RefreshExpiresAt.ShouldBe(Now.AddDays(30));
        refreshTokens.Added.ShouldHaveSingleItem();
        refreshTokens.Added[0].SecurityStamp.ShouldBe(user.SecurityStamp);
        refreshTokens.RevokedHashes.ShouldBe(["hashed:original"]);
        replay.Error!.Code.ShouldBe("AUTH_UNAUTHENTICATED");
    }

    [Fact]
    public async Task Refresh_RejectsTokenWhenUserSecurityStampChanged()
    {
        var user = UserRecordFactory.Create(securityStamp: "rotated");
        var refreshTokens = new FakeRefreshTokenRepository { ActiveToken = TokenFor(user, "original-stamp") };
        var handler = CreateHandler(user, refreshTokens);

        var result = await handler.HandleAsync(new RefreshCommand("original"));

        result.Error!.Code.ShouldBe("AUTH_UNAUTHENTICATED");
        refreshTokens.Added.ShouldBeEmpty();
    }

    [Fact]
    public async Task Refresh_RejectsTokenWhenAnotherRequestClaimsIt()
    {
        var user = UserRecordFactory.Create();
        var refreshTokens = new FakeRefreshTokenRepository
        {
            ActiveToken = TokenFor(user, user.SecurityStamp),
            CanClaimToken = false,
        };
        var handler = CreateHandler(user, refreshTokens);

        var result = await handler.HandleAsync(new RefreshCommand("original"));

        result.Error!.Code.ShouldBe("AUTH_UNAUTHENTICATED");
        refreshTokens.Added.ShouldBeEmpty();
    }

    private static RefreshTokenRecord TokenFor(UserRecord user, string stamp) =>
        new(Guid.CreateVersion7(), user.Id, "hashed:original", Now.AddHours(1), true, null, Now, stamp);

    private static RefreshHandler CreateHandler(UserRecord user, FakeRefreshTokenRepository refreshTokens)
    {
        var users = new FakeUserRepository();
        users.Users.Add(user);
        return new RefreshHandler(users, refreshTokens, new FakeTokenService(), new FakeUnitOfWork(), new FakeTimeProvider(Now));
    }
}
