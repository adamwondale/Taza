using Taza.Domain.Common;

namespace Taza.Application.Features.Users;

internal static class UserFields
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to manage users.");

    public static DomainError NotFound { get; } =
        new("USER_NOT_FOUND", "The user was not found.");

    public static bool IsPhoneValid(string? phone)
    {
        if (phone is null || phone.Length > 50)
        {
            return phone is null;
        }

        if (string.IsNullOrWhiteSpace(phone))
        {
            return true;
        }

        var digits = phone.Count(char.IsAsciiDigit);
        return digits is >= 7 and <= 15
            && phone.All(character => char.IsAsciiDigit(character) || "+ ()-.".Contains(character));
    }

    public static bool IsPasswordValid(string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length is >= 8 and <= 1024;
}
