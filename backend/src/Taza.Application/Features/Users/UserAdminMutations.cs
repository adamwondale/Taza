using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;

namespace Taza.Application.Features.Users;

public sealed class UserAdminMutations(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    IUserAuthSnapshotStore snapshots,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    // The change returns whether the mutation requires revocation of existing sessions.
    internal async Task<Result<UserDto>> ApplyAsync(
        Guid userId,
        Func<UserRecord, CancellationToken, Task<Result<bool>>> change,
        CancellationToken cancellationToken)
    {
        var result = await unitOfWork.WithTransactionAsync(async ct =>
        {
            var user = await users.FindByIdForUpdateAsync(userId, ct);
            if (user is null)
            {
                return Result.Failure<UserDto>(UserFields.NotFound);
            }

            var previousStamp = user.SecurityStamp;
            var changeResult = await change(user, ct);
            if (!changeResult.IsSuccess)
            {
                return Result.Failure<UserDto>(changeResult.Error!);
            }

            var revokeSessions = changeResult.Value;
            if (revokeSessions && string.Equals(previousStamp, user.SecurityStamp, StringComparison.Ordinal))
            {
                user.SecurityStamp = Guid.NewGuid().ToString("N");
            }

            var savedUser = await users.UpdateAsync(user, ct);
            if (!savedUser.IsSuccess)
            {
                return Result.Failure<UserDto>(savedUser.Error!);
            }

            if (revokeSessions)
            {
                await refreshTokens.RevokeAllForUserAsync(user.Id, timeProvider.GetUtcNow(), ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(UserDto.From(user));
        }, cancellationToken);

        if (result.IsSuccess)
        {
            await snapshots.InvalidateAsync(userId, CancellationToken.None);
        }

        return result;
    }
}
