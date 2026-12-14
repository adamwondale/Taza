using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Auth;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Auth;

[Trait("Phase", "P01")]
public sealed class LoginHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsInvalidCredentials()
    {
        // UT-01-14
        var user = UserRecordFactory.Create();
        var users = new FakeUserRepository { PasswordMatches = false };
        users.Users.Add(user);
        var rateLimiter = new FakeLoginRateLimiter();
        var handler = CreateHandler(users, rateLimiter, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new LoginCommand("accountant", "wrong", RememberDevice: false));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error!.Code.ShouldBe("AUTH_INVALID_CREDENTIALS");
        rateLimiter.Failures.ShouldBe(["accountant"]);
    }

    [Fact]
    public async Task Login_DeactivatedUser_ReturnsInvalidCredentials()
    {
        // UT-01-15
        var user = UserRecordFactory.Create(isActive: false);
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var rateLimiter = new FakeLoginRateLimiter();
        var handler = CreateHandler(users, rateLimiter, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new LoginCommand("accountant", "Test@12345", RememberDevice: false));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error!.Code.ShouldBe("AUTH_INVALID_CREDENTIALS");
        rateLimiter.Failures.ShouldBe(["accountant"]);
    }

    [Fact]
    public async Task Login_Success_ReturnsPermissionsOfRole()
    {
        // UT-01-16
        var user = UserRecordFactory.Create();
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var rateLimiter = new FakeLoginRateLimiter();
        var refreshTokens = new FakeRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var handler = CreateHandler(users, rateLimiter, unitOfWork, refreshTokens);

        var result = await handler.HandleAsync(new LoginCommand("accountant", "Test@12345", RememberDevice: false));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Response.AccessToken.ShouldBe("access-token");
        result.Value.Response.User.Permissions
            .SetEquals(PermissionMatrix.For(Role.Accountant))
            .ShouldBeTrue();
        result.Value.RefreshToken.ShouldBe("refresh-token");
        result.Value.RefreshExpiresAt.ShouldBe(Now.AddHours(12));
        refreshTokens.Added.ShouldHaveSingleItem();
        refreshTokens.Added[0].TokenHash.ShouldBe("hashed:refresh-token");
        refreshTokens.Added[0].RememberDevice.ShouldBeFalse();
        unitOfWork.SaveCalls.ShouldBe(1);
        rateLimiter.Resets.ShouldBe(["accountant"]);
    }

    [Fact]
    public async Task Login_WithRememberDevice_ExtendsRefreshTo30Days()
    {
        var user = UserRecordFactory.Create();
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var handler = CreateHandler(users, new FakeLoginRateLimiter(), new FakeUnitOfWork());

        var result = await handler.HandleAsync(new LoginCommand("accountant", "Test@12345", RememberDevice: true));

        result.IsSuccess.ShouldBeTrue();
        result.Value.RefreshExpiresAt.ShouldBe(Now.AddDays(30));
    }

    [Fact]
    public async Task Login_WhenRateLimited_ReturnsRateLimitedWithoutPasswordCheck()
    {
        // UT-01-21
        var users = new FakeUserRepository();
        users.Users.Add(UserRecordFactory.Create());
        var rateLimiter = new FakeLoginRateLimiter { Limited = true };
        var handler = CreateHandler(users, rateLimiter, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new LoginCommand("accountant", "Test@12345", RememberDevice: false));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error!.Code.ShouldBe("AUTH_RATE_LIMITED");
        users.CheckPasswordCalls.ShouldBe(0);
    }

    [Fact]
    public async Task Login_WithRegisteredPhone_SharesUsernameRateLimit()
    {
        var user = UserRecordFactory.Create();
        var users = new FakeUserRepository { PasswordMatches = false };
        users.Users.Add(user);
        var rateLimiter = new FakeLoginRateLimiter();
        var handler = CreateHandler(users, rateLimiter, new FakeUnitOfWork());

        var failure = await handler.HandleAsync(new LoginCommand(user.Phone!, "wrong"));
        users.PasswordMatches = true;
        var success = await handler.HandleAsync(new LoginCommand(user.Phone!, "Test@12345"));

        failure.Error!.Code.ShouldBe("AUTH_INVALID_CREDENTIALS");
        success.IsSuccess.ShouldBeTrue();
        success.Value.Response.User.UserName.ShouldBe(user.UserName);
        rateLimiter.Failures.ShouldBe([user.UserName]);
        rateLimiter.Resets.ShouldBe([user.UserName]);
    }

    private static LoginHandler CreateHandler(
        FakeUserRepository users,
        FakeLoginRateLimiter rateLimiter,
        FakeUnitOfWork unitOfWork,
        FakeRefreshTokenRepository? refreshTokens = null)
    {
        return new LoginHandler(
            users,
            refreshTokens ?? new FakeRefreshTokenRepository(),
            new FakeTokenService(),
            rateLimiter,
            unitOfWork,
            new FakeTimeProvider(Now));
    }
}
