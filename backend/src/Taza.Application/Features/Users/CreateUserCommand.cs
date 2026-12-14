using Taza.Domain.Users;

namespace Taza.Application.Features.Users;

public sealed record CreateUserCommand(
    string UserName,
    string Name,
    Role Role,
    int Floor,
    string Password,
    string? Phone = null);
