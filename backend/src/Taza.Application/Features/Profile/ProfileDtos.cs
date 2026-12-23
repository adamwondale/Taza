using Taza.Application.Common.Auth;
using Taza.Domain.Common;
using Taza.Domain.Notifications;
using Taza.Domain.Users;

namespace Taza.Application.Features.Profile;

public sealed record MeDto(
    Guid Id,
    string UserName,
    string Name,
    Role Role,
    int Floor,
    string Language,
    string CalendarPref,
    IReadOnlySet<string> Permissions,
    DateOnly ServerToday,
    bool TelegramLinked,
    IReadOnlyList<string> NotificationMutedTypes,
    IReadOnlyList<string> CriticalNotificationTypes)
{
    internal static MeDto From(UserRecord user, TimeProvider timeProvider) =>
        new(
            user.Id,
            user.UserName,
            user.Name,
            user.Role,
            user.Floor,
            user.Language,
            user.CalendarPref,
            PermissionMatrix.For(user.Role),
            timeProvider.GetAddisAbabaToday(),
            user.TelegramChatId is not null,
            user.NotificationMutedTypes,
            NotificationTypes.CriticalTypes.OrderBy(t => t, StringComparer.Ordinal).ToArray());
}
