using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;

namespace Taza.Application.Features.Users;

public sealed class ResetPasswordHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    UserAdminMutations mutations)
{
    public async Task<Result> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.UsersManage))
        {
            return Result.Failure(UserFields.Forbidden);
        }

        if (!UserFields.IsPasswordValid(command.NewPassword))
        {
            return Result.Failure(ValidationErrors.For("newPassword", "Password length must be between 8 and 1024 characters."));
        }

        return await mutations.ApplyAsync(command.UserId, async (user, ct) =>
        {
            var reset = await users.ResetPasswordAsync(user, command.NewPassword, ct);
            return reset.IsSuccess ? Result.Success(true) : Result.Failure<bool>(reset.Error!);
        }, cancellationToken);
    }
}
