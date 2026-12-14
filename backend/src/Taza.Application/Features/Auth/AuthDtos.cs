using Taza.Domain.Users;

namespace Taza.Application.Features.Auth;

public sealed record AuthUserDto(
    Guid Id,
    string UserName,
    string Name,
    Role Role,
    int Floor,
    string Language,
    string CalendarPref,
    IReadOnlySet<string> Permissions);

public sealed record AuthResponseDto(string AccessToken, AuthUserDto User);

public sealed record LoginResult(
    AuthResponseDto Response,
    string RefreshToken,
    DateTimeOffset RefreshExpiresAt);
