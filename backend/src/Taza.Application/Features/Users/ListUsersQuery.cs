using Taza.Domain.Users;

namespace Taza.Application.Features.Users;

public sealed record ListUsersQuery(
    string? Q = null,
    Role? Role = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 25);
