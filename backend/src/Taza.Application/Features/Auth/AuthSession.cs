using Taza.Application.Common.Auth;
using Taza.Domain.Common;

namespace Taza.Application.Features.Auth;

internal static class AuthSession
{
    public static DomainError Unauthenticated { get; } =
        new("AUTH_UNAUTHENTICATED", "Authentication is required.");

    public static (LoginResult Session, RefreshTokenRecord Credential) Create(
        UserRecord user,
        ITokenService tokens,
        DateTimeOffset now,
        bool rememberDevice)
    {
        var accessToken = tokens.IssueAccessToken(user.ToSnapshot());
        var refreshToken = tokens.GenerateRefreshToken();
        var expiresAt = rememberDevice ? now.AddDays(30) : now.AddHours(12);
        var identity = new AuthUserDto(
            user.Id,
            user.UserName,
            user.Name,
            user.Role,
            user.Floor,
            user.Language,
            user.CalendarPref,
            PermissionMatrix.For(user.Role));

        return (
            new LoginResult(new AuthResponseDto(accessToken.AccessToken, identity), refreshToken, expiresAt),
            new RefreshTokenRecord(
                Guid.CreateVersion7(), user.Id, tokens.HashRefreshToken(refreshToken),
                expiresAt, rememberDevice, null, now, user.SecurityStamp));
    }
}
