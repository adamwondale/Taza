using Taza.Application.Common.Auth;
using Taza.Domain.Common;

namespace Taza.Application.Features.Users;

public sealed class DeactivateUserHandler(ICurrentUser currentUser, UserAdminMutations mutations)
{
    public async Task<Result> HandleAsync(DeactivateUserCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.UsersManage))
        {
            return Result.Failure(UserFields.Forbidden);
        }

        return await mutations.ApplyAsync(command.UserId, (user, _) =>
        {
            user.IsActive = false;
            return Task.FromResult(Result.Success(true));
        }, cancellationToken);
    }
}
