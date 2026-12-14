namespace Taza.Application.Common.Auth;

public sealed record RefreshTokenRecord(
    Guid Id,
    Guid UserId,
    string TokenHash,
    DateTimeOffset ExpiresAt,
    bool RememberDevice,
    DateTimeOffset? RevokedAt,
    DateTimeOffset CreatedAt,
    string SecurityStamp);

public interface IRefreshTokenRepository
{
    Task AddAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default);

    Task<RefreshTokenRecord?> FindActiveByHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task RevokeByHashAsync(string tokenHash, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<bool> TryRevokeActiveByHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
