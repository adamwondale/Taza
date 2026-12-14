namespace Taza.Application.Common.Auth;

public sealed record AccessTokenResult(string AccessToken, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessTokenResult IssueAccessToken(UserAuthSnapshot snapshot);

    string GenerateRefreshToken();

    string HashRefreshToken(string refreshToken);
}
