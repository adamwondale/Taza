using Taza.Application.Common.Auth;
using Taza.Domain.Users;

namespace Taza.Application.Features.Users;

public sealed record UserDto(
    Guid Id,
    string UserName,
    string Name,
    Role Role,
    int Floor,
    string? Phone,
    bool IsActive,
    string Language,
    string CalendarPref)
{
    internal static UserDto From(UserRecord user) =>
        new(user.Id, user.UserName, user.Name, user.Role, user.Floor, user.Phone,
            user.IsActive, user.Language, user.CalendarPref);
}
