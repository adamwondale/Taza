using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Application.Features.Users;

public sealed class UpdateUserHandler(ICurrentUser currentUser, UserAdminMutations mutations)
{
    public Task<Result<UserDto>> HandleAsync(UpdateUserCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.UsersManage))
        {
            return Task.FromResult(Result.Failure<UserDto>(UserFields.Forbidden));
        }

        return mutations.ApplyAsync(
            command.UserId, (user, _) => Task.FromResult(ApplyUpdates(user, command)), cancellationToken);
    }

    private static Result<bool> ApplyUpdates(UserRecord user, UpdateUserCommand command)
    {
        if (command.Name is { } name && (string.IsNullOrWhiteSpace(name) || name.Length > 256))
        {
            return Result.Failure<bool>(ValidationErrors.For("name", "Enter a name of at most 256 characters."));
        }

        if (!UserFields.IsPhoneValid(command.Phone))
        {
            return Result.Failure<bool>(ValidationErrors.For("phone", "Enter a valid phone number."));
        }

        var role = command.Role ?? user.Role;
        if (!Enum.IsDefined(role))
        {
            return Result.Failure<bool>(ValidationErrors.For("role", "Choose a valid role."));
        }

        var floor = command.Floor ?? user.Floor;
        if (!FloorRules.IsValidFloor(role, floor))
        {
            return Result.Failure<bool>(ValidationErrors.For("floor", "Choose the floor assigned to this role."));
        }

        var isActive = command.IsActive ?? user.IsActive;
        var revokeSessions = role != user.Role || floor != user.Floor || isActive != user.IsActive;
        user.Name = command.Name?.Trim() ?? user.Name;
        if (command.Phone is { } phone)
        {
            user.Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        }
        user.Role = role;
        user.Floor = floor;
        user.IsActive = isActive;
        return Result.Success(revokeSessions);
    }
}
