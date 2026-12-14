using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Auth;
using Taza.Domain.Common;

namespace Taza.Application.Features.Profile;

public sealed class UpdateMeHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IUserAuthSnapshotStore snapshots,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly UpdateMeValidator Validator = new();

    public async Task<Result<MeDto>> HandleAsync(UpdateMeCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser is not { IsAuthenticated: true, UserId: { } id })
        {
            return Result.Failure<MeDto>(AuthSession.Unauthenticated);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<MeDto>(ValidationErrors.From(validation));
        }

        var result = await unitOfWork.WithTransactionAsync(async ct =>
        {
            var user = await users.FindByIdForUpdateAsync(id, ct);
            if (user is not { IsActive: true })
            {
                return Result.Failure<MeDto>(AuthSession.Unauthenticated);
            }

            user.Language = command.Language ?? user.Language;
            user.CalendarPref = command.CalendarPref ?? user.CalendarPref;
            var saved = await users.UpdateAsync(user, ct);
            if (!saved.IsSuccess)
            {
                return Result.Failure<MeDto>(saved.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(MeDto.From(user, timeProvider));
        }, cancellationToken);

        if (result.IsSuccess)
        {
            await snapshots.InvalidateAsync(id, CancellationToken.None);
        }

        return result;
    }
}
