using Microsoft.AspNetCore.Identity;
using Taza.Domain.Users;

namespace Taza.Infrastructure.Auth;

public sealed class TazaUser : IdentityUser<Guid>
{
    public TazaUser()
    {
        Id = Guid.CreateVersion7();
    }

    public string Name { get; set; } = string.Empty;

    public string? NormalizedPhoneNumber { get; set; }

    public Role Role { get; set; }

    public int Floor { get; set; }

    public string Language { get; set; } = "en";

    public string CalendarPref { get; set; } = "ethiopian";

    public bool IsActive { get; set; } = true;

    public long? TelegramChatId { get; set; }

    public string[] NotificationMutedTypes { get; set; } = [];
}
