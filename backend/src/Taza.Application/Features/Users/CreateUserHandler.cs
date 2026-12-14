using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;

namespace Taza.Application.Features.Users;

public sealed class CreateUserHandler(ICurrentUser currentUser, IUserRepository users)
{
    private static readonly CreateUserValidator Validator = new();

    public async Task<Result<UserDto>> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.UsersManage))
        {
            return Result.Failure<UserDto>(UserFields.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<UserDto>(ValidationErrors.From(validation));
        }

        var user = new UserRecord
        {
            UserName = command.UserName,
            Name = command.Name.Trim(),
            Floor = command.Floor,
            Role = command.Role,
            Phone = string.IsNullOrWhiteSpace(command.Phone) ? null : command.Phone.Trim(),
        };
        var result = await users.CreateAsync(user, command.Password, cancellationToken);
        return result.IsSuccess
            ? Result.Success(UserDto.From(result.Value))
            : Result.Failure<UserDto>(result.Error!);
    }
}
