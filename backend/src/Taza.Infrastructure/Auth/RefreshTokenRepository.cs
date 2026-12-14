using Microsoft.EntityFrameworkCore;
using Taza.Application.Common.Auth;
using Taza.Infrastructure.Persistence;

namespace Taza.Infrastructure.Auth;

public sealed class RefreshTokenRepository(TazaDbContext db) : IRefreshTokenRepository
{
    public Task AddAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = token.Id,
            UserId = token.UserId,
            TokenHash = token.TokenHash,
            SecurityStamp = token.SecurityStamp,
            ExpiresAt = token.ExpiresAt,
            RememberDevice = token.RememberDevice,
            RevokedAt = token.RevokedAt,
            CreatedAt = token.CreatedAt,
        });
        return Task.CompletedTask;
    }

    public Task<RefreshTokenRecord?> FindActiveByHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        ActiveByHash(tokenHash, now)
            .Select(token => new RefreshTokenRecord(
                token.Id,
                token.UserId,
                token.TokenHash,
                token.ExpiresAt,
                token.RememberDevice,
                token.RevokedAt,
                token.CreatedAt,
                token.SecurityStamp))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> TryRevokeActiveByHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await RevokeAsync(ActiveByHash(tokenHash, now), now, cancellationToken) == 1;

    public Task RevokeAllForUserAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        RevokeAsync(db.RefreshTokens.Where(token => token.UserId == userId && token.RevokedAt == null),
            now, cancellationToken);

    public Task RevokeByHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        RevokeAsync(db.RefreshTokens.Where(token => token.TokenHash == tokenHash && token.RevokedAt == null),
            now, cancellationToken);

    private IQueryable<RefreshToken> ActiveByHash(string tokenHash, DateTimeOffset now) =>
        db.RefreshTokens.Where(token => token.TokenHash == tokenHash && token.RevokedAt == null && token.ExpiresAt > now);

    private static Task<int> RevokeAsync(
        IQueryable<RefreshToken> tokens,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        tokens.ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAt, now), cancellationToken);
}
