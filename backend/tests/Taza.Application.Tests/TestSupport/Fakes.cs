using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Application.Tests.TestSupport;

internal sealed class TestCurrentUser : ICurrentUser
{
    public Guid? UserId { get; init; } = Guid.CreateVersion7();

    public string? UserName { get; init; } = "tester";

    public Role? Role { get; init; }

    public int? Floor { get; init; } = 1;

    public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public bool IsAuthenticated => UserId is not null;

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    public static TestCurrentUser For(Role role) => new()
    {
        Role = role,
        UserName = role.ToString(),
        Permissions = PermissionMatrix.For(role),
    };

    public static TestCurrentUser Anonymous() => new()
    {
        UserId = null,
        UserName = null,
        Role = null,
        Floor = null,
        Permissions = new HashSet<string>(StringComparer.Ordinal),
    };
}

internal static class UserRecordFactory
{
    public static UserRecord Create(
        string userName = "accountant",
        Role role = Role.Accountant,
        int floor = 1,
        bool isActive = true,
        string securityStamp = "stamp-1")
    {
        return new UserRecord
        {
            Id = Guid.CreateVersion7(),
            UserName = userName,
            Name = userName,
            Phone = "0911000000",
            Role = role,
            Floor = floor,
            Language = "en",
            CalendarPref = "ethiopian",
            IsActive = isActive,
            SecurityStamp = securityStamp,
        };
    }
}

internal sealed class FakeUserRepository : IUserRepository
{
    public List<UserRecord> Users { get; } = [];

    public bool PasswordMatches { get; set; } = true;

    public Result<UserRecord>? CreateResult { get; set; }

    public int CheckPasswordCalls { get; private set; }

    public int CreateCalls { get; private set; }

    public int UpdateCalls { get; private set; }

    public int ResetPasswordCalls { get; private set; }

    public Task<UserRecord?> FindByUserNameAsync(string userName, CancellationToken ct = default) =>
        Task.FromResult(Users.FirstOrDefault(
            u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase)));

    public Task<UserRecord?> FindByLoginAsync(string login, CancellationToken ct = default) =>
        Task.FromResult(Users.FirstOrDefault(u =>
            string.Equals(u.UserName, login, StringComparison.OrdinalIgnoreCase)
            || string.Equals(u.Phone, login, StringComparison.Ordinal)));

    public Task<UserRecord?> FindByIdAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));

    public Task<UserRecord?> FindByIdForUpdateAsync(Guid userId, CancellationToken ct = default) =>
        FindByIdAsync(userId, ct);

    public Task<bool> CheckPasswordAsync(UserRecord? user, string password, CancellationToken ct = default)
    {
        CheckPasswordCalls++;
        return Task.FromResult(user is not null && PasswordMatches);
    }

    public Task<(IReadOnlyList<UserRecord> Items, int Total)> ListAsync(
        UserListFilter filter,
        CancellationToken ct = default)
    {
        IEnumerable<UserRecord> query = Users;

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            query = query.Where(u =>
                u.UserName.Contains(filter.Query, StringComparison.OrdinalIgnoreCase)
                || u.Name.Contains(filter.Query, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.Role is not null)
        {
            query = query.Where(u => u.Role == filter.Role);
        }

        if (filter.IsActive is not null)
        {
            query = query.Where(u => u.IsActive == filter.IsActive);
        }

        var matched = query.OrderBy(u => u.UserName, StringComparer.Ordinal).ToList();
        var items = matched
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToList();

        return Task.FromResult(((IReadOnlyList<UserRecord>)items, matched.Count));
    }

    public Task<Result<UserRecord>> CreateAsync(UserRecord user, string password, CancellationToken ct = default)
    {
        CreateCalls++;
        if (CreateResult is not null)
        {
            return Task.FromResult(CreateResult);
        }

        Users.Add(user);
        return Task.FromResult(Result.Success(user));
    }

    public Task<Result> UpdateAsync(UserRecord user, CancellationToken ct = default)
    {
        UpdateCalls++;
        return Task.FromResult(Result.Success());
    }

    public Task<Result> ResetPasswordAsync(UserRecord user, string newPassword, CancellationToken ct = default)
    {
        ResetPasswordCalls++;
        return Task.FromResult(Result.Success());
    }
}

internal sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    public List<RefreshTokenRecord> Added { get; } = [];

    public List<Guid> RevokedUsers { get; } = [];

    public List<string> RevokedHashes { get; } = [];

    public RefreshTokenRecord? ActiveToken { get; set; }
    public bool CanClaimToken { get; set; } = true;

    public Task AddAsync(RefreshTokenRecord token, CancellationToken ct = default)
    {
        Added.Add(token);
        return Task.CompletedTask;
    }

    public Task<RefreshTokenRecord?> FindActiveByHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken ct = default) =>
        Task.FromResult(ActiveToken is { RevokedAt: null } token
            && token.TokenHash == tokenHash
            && token.ExpiresAt > now ? token : null);

    public Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        RevokedUsers.Add(userId);
        return Task.CompletedTask;
    }

    public Task RevokeByHashAsync(string tokenHash, DateTimeOffset now, CancellationToken ct = default)
    {
        RevokedHashes.Add(tokenHash);
        return Task.CompletedTask;
    }

    public Task<bool> TryRevokeActiveByHashAsync(string tokenHash, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!CanClaimToken || ActiveToken?.TokenHash != tokenHash)
        {
            return Task.FromResult(false);
        }

        RevokedHashes.Add(tokenHash);
        ActiveToken = null;
        return Task.FromResult(true);
    }
}

internal sealed class FakeTokenService : ITokenService
{
    public string NewRefreshToken { get; set; } = "refresh-token";

    public AccessTokenResult IssueAccessToken(UserAuthSnapshot snapshot) =>
        new("access-token", new DateTimeOffset(2026, 12, 10, 8, 15, 0, TimeSpan.Zero));

    public string GenerateRefreshToken() => NewRefreshToken;

    public string HashRefreshToken(string refreshToken) => $"hashed:{refreshToken}";
}

internal sealed class FakeLoginRateLimiter : ILoginRateLimiter
{
    public bool Limited { get; set; }

    public int? RetryAfterSeconds { get; set; }

    public List<string> Failures { get; } = [];

    public List<string> Resets { get; } = [];

    public int ClearAllCalls { get; private set; }

    public bool IsLimited(string userName) => Limited;

    public int? TryGetRetryAfterSeconds(string userName) => RetryAfterSeconds;

    public void RecordFailure(string userName) => Failures.Add(userName);

    public void Reset(string userName) => Resets.Add(userName);

    public void ClearAll() => ClearAllCalls++;
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCalls { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCalls++;
        return Task.FromResult(1);
    }

    public async Task<T> WithTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default) =>
        await action(cancellationToken);
}

internal sealed class FakeUserAuthSnapshotStore : IUserAuthSnapshotStore
{
    public Dictionary<Guid, UserAuthSnapshot> Snapshots { get; } = [];

    public List<Guid> Invalidated { get; } = [];

    public Task<UserAuthSnapshot?> GetAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Snapshots.TryGetValue(userId, out var snapshot) ? snapshot : null);

    public Task InvalidateAsync(Guid userId, CancellationToken ct = default)
    {
        Invalidated.Add(userId);
        Snapshots.Remove(userId);
        return Task.CompletedTask;
    }
}
