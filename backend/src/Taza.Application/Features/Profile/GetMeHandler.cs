using Taza.Application.Common.Auth;
using Taza.Application.Features.Auth;
using Taza.Domain.Common;

namespace Taza.Application.Features.Profile;

public sealed class GetMeHandler(ICurrentUser currentUser, IUserRepository users, TimeProvider timeProvider)
{
    public async Task<Result<MeDto>> HandleAsync(GetMeQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser is not { IsAuthenticated: true, UserId: { } id })
        {
            return Result.Failure<MeDto>(AuthSession.Unauthenticated);
        }

        var user = await users.FindByIdAsync(id, cancellationToken);
        return user is { IsActive: true }
            ? Result.Success(MeDto.From(user, timeProvider))
            : Result.Failure<MeDto>(AuthSession.Unauthenticated);
    }
}
