using Taza.Domain.Users;

namespace Taza.Application.Common.Auth;

public sealed record UserAuthSnapshot(
    Guid UserId,
    string UserName,
    string Name,
    Role Role,
    int Floor,
    bool IsActive,
    string SecurityStamp,
    string Language,
    string CalendarPref);
