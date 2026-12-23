using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Application.Common.Auth;

/// <summary>
/// Application-facing view of a user. The Application layer never references EF Core or Identity;
/// Infrastructure maps between this record and <c>TazaUser</c>.
/// </summary>
public sealed class UserRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public string UserName { get; init; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public Role Role { get; set; }

    public int Floor { get; set; }

    public string Language { get; set; } = "en";

    public string CalendarPref { get; set; } = "ethiopian";

    public bool IsActive { get; set; } = true;

    public string SecurityStamp { get; set; } = string.Empty;

    public long? TelegramChatId { get; set; }

    public string[] NotificationMutedTypes { get; set; } = [];

    public UserAuthSnapshot ToSnapshot() => new(
        Id,
        UserName,
        Name,
        Role,
        Floor,
        IsActive,
        SecurityStamp,
        Language,
        CalendarPref);
}

public sealed record UserListFilter(string? Query, Role? Role, bool? IsActive, int Page, int PageSize);

public interface IUserRepository
{
    Task<UserRecord?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default);

    Task<UserRecord?> FindByLoginAsync(string login, CancellationToken cancellationToken = default);

    Task<UserRecord?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserRecord?> FindByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> CheckPasswordAsync(UserRecord? user, string password, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<UserRecord> Items, int Total)> ListAsync(
        UserListFilter filter,
        CancellationToken cancellationToken = default);

    Task<Result<UserRecord>> CreateAsync(
        UserRecord user,
        string password,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateAsync(UserRecord user, CancellationToken cancellationToken = default);

    Task<Result> ResetPasswordAsync(
        UserRecord user,
        string newPassword,
        CancellationToken cancellationToken = default);
}
