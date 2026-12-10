using Taza.Domain.Users;

namespace Taza.Application.Common.Auth;

public interface ICurrentUser
{
    Guid? UserId { get; }

    string? UserName { get; }

    Role? Role { get; }

    int? Floor { get; }

    bool IsAuthenticated { get; }

    IReadOnlySet<string> Permissions { get; }

    bool HasPermission(string permission);
}
