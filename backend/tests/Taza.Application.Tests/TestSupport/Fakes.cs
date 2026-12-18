using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Clients;
using Taza.Application.Features.Items;
using Taza.Application.Features.Suppliers;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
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

internal sealed class FakeClientRepository : IClientRepository
{
    public List<Client> Clients { get; } = [];

    public Task<Client?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Clients.FirstOrDefault(c => c.Id == id));

    public Task<(IReadOnlyList<Client> Items, int Total)> ListAsync(
        string? query,
        ClientType? type,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Client> items = Clients;
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            var normalized = PhoneNormalizer.Normalize(term);
            items = items.Where(c =>
                c.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (c.Tin?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || c.PhonesSearch.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (normalized is not null && c.NormalizedPhones.Contains(normalized, StringComparer.Ordinal)));
        }

        if (type is { } filterType)
        {
            items = items.Where(c => c.Type == filterType);
        }

        var list = items.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return Task.FromResult(((IReadOnlyList<Client>)list.Skip((page - 1) * pageSize).Take(pageSize).ToList(), list.Count));
    }

    public Task<IReadOnlyList<Client>> FindPotentialDuplicatesAsync(
        IReadOnlyList<string> normalizedPhones,
        string? normalizedTin,
        Guid? excludeClientId = null,
        CancellationToken cancellationToken = default)
    {
        var matches = Clients
            .Where(c => excludeClientId is null || c.Id != excludeClientId.Value)
            .Where(c =>
                (normalizedPhones.Count > 0 && c.NormalizedPhones.Any(p => normalizedPhones.Contains(p, StringComparer.Ordinal)))
                || (normalizedTin is not null && string.Equals(c.Tin?.Trim(), normalizedTin, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        return Task.FromResult<IReadOnlyList<Client>>(matches);
    }

    public Task AddAsync(Client client, CancellationToken cancellationToken = default)
    {
        Clients.Add(client);
        return Task.CompletedTask;
    }
}

internal sealed class FakeItemRepository : IItemRepository
{
    public List<Item> Items { get; } = [];

    public List<Location> Locations { get; } =
    [
        Location.Create(Location.Store2F, "2nd Floor Store", "የ2ኛ ፎቅ መጋዘን", 2),
        Location.Create(Location.Store6F, "6th Floor Store", "የ6ኛ ፎቅ መጋዘን", 6),
    ];

    public Task<Item?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(i => i.Id == id));

    public Task<bool> ExistsByCodeAsync(
        string normalizedCode,
        Guid? excludeItemId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Any(i =>
            string.Equals(i.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)
            && (excludeItemId is null || i.Id != excludeItemId.Value)));

    public Task<(IReadOnlyList<Item> Items, int Total)> ListAsync(
        string? query,
        string? category,
        bool? active,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Item> items = Items;
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            items = items.Where(i =>
                i.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.NameEn.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.NameAm.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            items = items.Where(i => string.Equals(i.Category, category.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (active is { } isActive)
        {
            items = items.Where(i => i.Active == isActive);
        }

        var list = items.OrderBy(i => i.Code, StringComparer.Ordinal).ToList();
        return Task.FromResult(((IReadOnlyList<Item>)list.Skip((page - 1) * pageSize).Take(pageSize).ToList(), list.Count));
    }

    public Task AddAsync(Item item, CancellationToken cancellationToken = default)
    {
        Items.Add(item);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<string, Location>> GetLocationsByCodeAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, Location>>(
            Locations.ToDictionary(l => l.Code, StringComparer.OrdinalIgnoreCase));

    public Task<IReadOnlyList<Location>> ListLocationsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Location>>(Locations.OrderBy(l => l.Floor).ToList());
}

internal sealed class FakeSupplierRepository : ISupplierRepository
{
    public List<Supplier> Suppliers { get; } = [];

    public Task<(IReadOnlyList<Supplier> Items, int Total)> ListAsync(
        string? query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Supplier> items = Suppliers;
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            items = items.Where(s =>
                s.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (s.Phone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var list = items.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return Task.FromResult(((IReadOnlyList<Supplier>)list.Skip((page - 1) * pageSize).Take(pageSize).ToList(), list.Count));
    }

    public Task AddAsync(Supplier supplier, CancellationToken cancellationToken = default)
    {
        Suppliers.Add(supplier);
        return Task.CompletedTask;
    }
}
