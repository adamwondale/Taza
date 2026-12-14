using Taza.Domain.Users;

namespace Taza.Application.Features.Users;

public sealed record UpdateUserCommand(
    Guid UserId,
    string? Name = null,
    Role? Role = null,
    int? Floor = null,
    string? Phone = null,
    bool? IsActive = null);
