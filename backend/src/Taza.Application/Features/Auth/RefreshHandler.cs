using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;

namespace Taza.Application.Features.Auth;

public sealed class RefreshHandler(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    ITokenService tokens,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<LoginResult>> HandleAsync(RefreshCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Result.Failure<LoginResult>(AuthSession.Unauthenticated);
        }

        var hash = tokens.HashRefreshToken(command.RefreshToken);
        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var original = await refreshTokens.FindActiveByHashAsync(hash, timeProvider.GetUtcNow(), ct);
            if (original is null)
            {
                return Result.Failure<LoginResult>(AuthSession.Unauthenticated);
            }

            var user = await users.FindByIdForUpdateAsync(original.UserId, ct);
            if (user is not { IsActive: true }
                || string.IsNullOrEmpty(user.SecurityStamp)
                || !string.Equals(original.SecurityStamp, user.SecurityStamp, StringComparison.Ordinal))
            {
                return Result.Failure<LoginResult>(AuthSession.Unauthenticated);
            }

            var now = timeProvider.GetUtcNow();
            if (!await refreshTokens.TryRevokeActiveByHashAsync(hash, now, ct))
            {
                return Result.Failure<LoginResult>(AuthSession.Unauthenticated);
            }

            var (session, credential) = AuthSession.Create(user, tokens, now, original.RememberDevice);
            await refreshTokens.AddAsync(credential, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(session);
        }, cancellationToken);
    }
}
