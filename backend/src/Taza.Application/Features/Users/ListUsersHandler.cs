using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Models;
using Taza.Domain.Common;

namespace Taza.Application.Features.Users;

public sealed class ListUsersHandler(ICurrentUser currentUser, IUserRepository users)
{
    public async Task<Result<PagedResult<UserDto>>> HandleAsync(
        ListUsersQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.UsersManage))
        {
            return Result.Failure<PagedResult<UserDto>>(UserFields.Forbidden);
        }

        if (query.PageSize is < 1 or > 100)
        {
            return Result.Failure<PagedResult<UserDto>>(ValidationErrors.For("pageSize", "Page size must be between 1 and 100."));
        }

        if (query.Page < 1 || (query.Page - 1L) * query.PageSize > int.MaxValue)
        {
            return Result.Failure<PagedResult<UserDto>>(ValidationErrors.For("page", "Page is out of range."));
        }

        if (query.Role is { } role && !Enum.IsDefined(role))
        {
            return Result.Failure<PagedResult<UserDto>>(ValidationErrors.For("role", "Choose a valid role."));
        }

        var filter = new UserListFilter(query.Q?.Trim(), query.Role, query.IsActive, query.Page, query.PageSize);
        var (items, total) = await users.ListAsync(filter, cancellationToken);
        return Result.Success(new PagedResult<UserDto>(items.Select(UserDto.From).ToArray(), total));
    }
}
