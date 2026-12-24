using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Clients;
using Taza.Application.Features.Items;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Stock;
using Taza.Application.Features.Suppliers;
using Taza.Application.Features.Tickets;
using Taza.Application.Files;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Files;
using Taza.Domain.Inventory;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;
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

internal sealed class RollbackFakeUnitOfWork : IUnitOfWork
{
    public int SaveCalls { get; private set; }

    public int RollbackCalls { get; private set; }

    public Action? OnRollback { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCalls++;
        return Task.FromResult(1);
    }

    public async Task<T> WithTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        var result = await action(cancellationToken);
        if (result is Result { IsSuccess: false })
        {
            RollbackCalls++;
            OnRollback?.Invoke();
        }

        return result;
    }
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

internal sealed class FakeOrderYearSequence : IOrderYearSequence
{
    public long NextValue { get; set; } = 1;

    public int? LastYear { get; private set; }

    public Task<long> NextAsync(int year, CancellationToken cancellationToken = default)
    {
        LastYear = year;
        var current = NextValue;
        NextValue++;
        return Task.FromResult(current);
    }
}

internal sealed class FakeOrderNumberGenerator : IOrderNumberGenerator
{
    public int NextCounter { get; set; } = 1;

    public int Year { get; set; } = 2026;

    public Task<string> NextAsync(CancellationToken cancellationToken = default)
    {
        var value = $"TZ-{Year:D4}-{NextCounter:D5}";
        NextCounter++;
        return Task.FromResult(value);
    }
}

internal sealed class FakeOrderRepository : IOrderRepository
{
    public List<Order> Orders { get; } = [];

    public Dictionary<Guid, string> ClientNames { get; } = [];

    public Dictionary<Guid, string> UserNames { get; } = [];

    public Task<Order?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Id == id));

    public Task<Order?> LockByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FindByIdAsync(id, cancellationToken);

    public Task<(IReadOnlyList<Order> Items, int Total)> ListAsync(
        OrderStatus? status,
        OrderCategory? category,
        Guid? clientId,
        bool? overdue,
        string? query,
        DateOnly today,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Order> items = Orders;

        if (status is { } filterStatus)
        {
            items = items.Where(o => o.Status == filterStatus);
        }

        if (category is { } filterCategory)
        {
            items = items.Where(o => o.Category == filterCategory);
        }

        if (clientId is { } filterClientId)
        {
            items = items.Where(o => o.ClientId == filterClientId);
        }

        if (overdue is { } isOverdue)
        {
            items = items.Where(o => o.IsOverdue(today) == isOverdue);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            items = items.Where(o =>
                o.OrderNo.Contains(term, StringComparison.OrdinalIgnoreCase)
                || o.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (ClientNames.TryGetValue(o.ClientId, out var clientName)
                    && clientName.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var list = items.OrderBy(o => o.Deadline).ThenBy(o => o.OrderNo, StringComparer.Ordinal).ToList();
        return Task.FromResult(((IReadOnlyList<Order>)list.Skip((page - 1) * pageSize).Take(pageSize).ToList(), list.Count));
    }

    public Task AddAsync(Order order, CancellationToken cancellationToken = default)
    {
        Orders.Add(order);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsClientAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(ClientNames.ContainsKey(clientId));

    public Task<string?> GetClientNameAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(ClientNames.TryGetValue(clientId, out var name) ? name : null);

    public Task<IReadOnlyDictionary<Guid, string>> GetClientNamesAsync(
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, string> result = clientIds
            .Distinct()
            .Where(id => ClientNames.ContainsKey(id))
            .ToDictionary(id => id, id => ClientNames[id]);
        return Task.FromResult(result);
    }

    public Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, string> result = userIds
            .Distinct()
            .Where(id => UserNames.ContainsKey(id))
            .ToDictionary(id => id, id => UserNames[id]);
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Order>> FindDesignQueueAsync(
        string assigneeFilter,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var query = Orders.Where(o => o.Status == OrderStatus.DesignInProgress);

        query = assigneeFilter switch
        {
            "me" => query.Where(o => o.AssignedDesignerId == currentUserId),
            "unassigned" => query.Where(o => o.AssignedDesignerId is null),
            _ => query,
        };

        IReadOnlyList<Order> result = query
            .OrderBy(o => o.Deadline)
            .ThenBy(o => o.OrderNo, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult(result);
    }
}

internal sealed class FakeFileStore : IFileStore
{
    public Dictionary<string, (byte[] Bytes, string ContentType)> Objects { get; } = new(StringComparer.Ordinal);

    public bool BucketEnsured { get; private set; }

    public Task EnsureBucketAsync(CancellationToken cancellationToken = default)
    {
        BucketEnsured = true;
        return Task.CompletedTask;
    }

    public async Task PutAsync(
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        Objects[key] = (ms.ToArray(), contentType);
    }

    public Task<Stream?> GetAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(Objects.TryGetValue(key, out var item)
            ? new MemoryStream(item.Bytes, writable: false)
            : null);

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        Objects.Remove(key);
        return Task.CompletedTask;
    }
}

internal sealed class FakeThumbnailGenerator : IThumbnailGenerator
{
    public GeneratedThumbnail? NextResult { get; set; } = new([0x89, 0x50, 0x4E, 0x47], "image/png");

    public Task<GeneratedThumbnail?> GenerateThumbnailAsync(
        Stream content,
        string extension,
        string mimeType,
        int maxDimensionPx = 400,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(NextResult);
}

internal sealed class FakeFileRepository : IFileRepository
{
    public List<StoredFile> Files { get; } = [];

    public Task AddAsync(StoredFile file, CancellationToken cancellationToken = default)
    {
        Files.Add(file);
        return Task.CompletedTask;
    }

    public Task<StoredFile?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Files.FirstOrDefault(f => f.Id == id));

    public Task<IReadOnlyList<StoredFile>> FindByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        var set = ids.ToHashSet();
        IReadOnlyList<StoredFile> matched = Files.Where(f => set.Contains(f.Id)).ToList();
        return Task.FromResult(matched);
    }
}

internal sealed class OrderBuilder
{
    private string _orderNo = "TZ-2026-00001";
    private Guid _clientId = Guid.CreateVersion7();
    private string _title = "Flyers";
    private OrderSpecifications? _specifications = new("Glossy 130gsm");
    private DateOnly _deadline = new(2026, 12, 5);
    private PaymentTerms _paymentTerms = PaymentTerms.OnDelivery;
    private OrderPriority _priority = OrderPriority.Normal;
    private bool _sampleRequired = true;
    private int _depositPercent = 50;
    private DepositGate _depositGate = DepositGate.BeforeProduction;
    private decimal _discount;
    private Guid _actorId = Guid.CreateVersion7();
    private DateTimeOffset _createdAt = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);
    private List<OrderLineInput> _lines =
    [
        new(OrderLineKind.Print, "A4 flyer", 1000m, "sheet", 12.50m),
    ];

    public OrderBuilder WithOrderNo(string orderNo)
    {
        _orderNo = orderNo;
        return this;
    }

    public OrderBuilder WithClientId(Guid clientId)
    {
        _clientId = clientId;
        return this;
    }

    public OrderBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    public OrderBuilder WithDeadline(DateOnly deadline)
    {
        _deadline = deadline;
        return this;
    }

    public OrderBuilder WithDiscount(decimal discount)
    {
        _discount = discount;
        return this;
    }

    public OrderBuilder WithActorId(Guid actorId)
    {
        _actorId = actorId;
        return this;
    }

    public OrderBuilder WithLines(params OrderLineInput[] lines)
    {
        _lines = [.. lines];
        return this;
    }

    public Order Build()
    {
        var result = Order.Create(
            _orderNo,
            _clientId,
            _title,
            _specifications,
            _deadline,
            _paymentTerms,
            _lines,
            _actorId,
            _createdAt,
            _priority,
            _sampleRequired,
            _depositPercent,
            _depositGate,
            _discount);

        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"OrderBuilder failed: {result.Error?.Code} {result.Error?.Message}");
        }

        return result.Value;
    }
}

internal sealed class FakeStockRepository : IStockRepository
{
    public List<Item> Items { get; } = [];

    public List<Location> Locations { get; } =
    [
        Location.Create(Location.Store2F, "2nd Floor Store", "የ2ኛ ፎቅ መጋዘን", FloorRules.PrintingFloor),
        Location.Create(Location.Store6F, "6th Floor Store", "የ6ኛ ፎቅ መጋዘን", FloorRules.GarmentFloor),
    ];

    public List<StockMovement> Movements { get; } = [];

    public List<DamageRequest> DamageRequests { get; } = [];

    public List<StockTransfer> Transfers { get; } = [];

    public List<StockCount> Counts { get; } = [];

    public Dictionary<Guid, string> UserNames { get; } = [];

    public Task<Item?> FindItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.FirstOrDefault(i => i.Id == itemId));

    public Task<Item?> FindItemByCodeAsync(string itemCode, CancellationToken cancellationToken = default)
    {
        var normalized = itemCode.Trim();
        return Task.FromResult(Items.FirstOrDefault(i =>
            string.Equals(i.Code, normalized, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<IReadOnlyDictionary<Guid, Item>> GetItemsByIdsAsync(
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, Item> dict = Items
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionary(i => i.Id);
        return Task.FromResult(dict);
    }

    public Task<Location?> FindLocationByCodeAsync(string locationCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(Locations.FirstOrDefault(l =>
            string.Equals(l.Code, locationCode, StringComparison.OrdinalIgnoreCase)));

    public Task<Location?> FindLocationByIdAsync(Guid locationId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Locations.FirstOrDefault(l => l.Id == locationId));

    public Task<IReadOnlyDictionary<Guid, Location>> GetLocationsByIdsAsync(
        IReadOnlyCollection<Guid> locationIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, Location> dict = Locations
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionary(l => l.Id);
        return Task.FromResult(dict);
    }

    public int LockCalls { get; private set; }

    public ItemLocation GetBalance(Guid itemId, Guid locationId) =>
        Items.First(i => i.Id == itemId).Locations.First(l => l.LocationId == locationId);

    public Task<ItemLocation> LockOrCreateItemLocationAsync(
        Guid itemId,
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        LockCalls++;
        var item = Items.First(i => i.Id == itemId);
        var existing = item.Locations.FirstOrDefault(l => l.LocationId == locationId);
        if (existing is not null)
        {
            return Task.FromResult(existing);
        }

        item.SetReorderLevel(locationId, 0m);
        return Task.FromResult(item.Locations.First(l => l.LocationId == locationId));
    }

    public Task AddMovementAsync(StockMovement movement, CancellationToken cancellationToken = default)
    {
        Movements.Add(movement);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(
        string? locationCode,
        string? itemQuery,
        StockState? state,
        CancellationToken cancellationToken = default)
    {
        var results = new List<StockBalanceDto>();
        foreach (var item in Items)
        {
            if (!string.IsNullOrWhiteSpace(itemQuery)
                && !item.Code.Contains(itemQuery, StringComparison.OrdinalIgnoreCase)
                && !item.NameEn.Contains(itemQuery, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var loc in item.Locations)
            {
                var location = Locations.FirstOrDefault(l => l.Id == loc.LocationId);
                if (location is null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(locationCode)
                    && !string.Equals(location.Code, locationCode, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var computed = StockStateCalculator.Compute(loc.Available, loc.ReorderLevel);
                if (state is not null && computed != state.Value)
                {
                    continue;
                }

                results.Add(new StockBalanceDto(
                    item.Id,
                    item.Code,
                    item.NameEn,
                    item.NameAm,
                    item.Unit,
                    location.Id,
                    location.Code,
                    location.NameEn,
                    location.NameAm,
                    loc.OnHand,
                    loc.Reserved,
                    loc.Available,
                    loc.ReorderLevel,
                    computed.ToString()));
            }
        }

        return Task.FromResult<IReadOnlyList<StockBalanceDto>>(results);
    }

    public Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(
        Guid? itemId,
        string? locationCode,
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var results = Movements
            .OrderByDescending(m => m.At)
            .Select(m =>
            {
                var item = Items.First(i => i.Id == m.ItemId);
                var loc = Locations.First(l => l.Id == m.LocationId);
                return new StockMovementDto(
                    m.Id,
                    m.ItemId,
                    item.Code,
                    item.NameEn,
                    item.NameAm,
                    m.LocationId,
                    loc.Code,
                    m.Type.ToString(),
                    m.Quantity,
                    m.UnitCost,
                    m.OrderId,
                    m.Reference,
                    m.Reason,
                    m.SupplierId,
                    m.ApprovedBy,
                    m.MovementDate,
                    m.At);
            })
            .ToList();
        return Task.FromResult<IReadOnlyList<StockMovementDto>>(results);
    }

    public Task AddDamageRequestAsync(DamageRequest request, CancellationToken cancellationToken = default)
    {
        DamageRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task<DamageRequest?> FindDamageRequestByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(DamageRequests.FirstOrDefault(r => r.Id == id));

    public Task<IReadOnlyList<DamageRequestDto>> ListDamageRequestsAsync(
        DamageRequestStatus? status,
        string? locationCode,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DamageRequestDto> list = DamageRequests
            .Where(r => status is null || r.Status == status.Value)
            .Select(r =>
            {
                var item = Items.First(i => i.Id == r.ItemId);
                var loc = Locations.First(l => l.Id == r.LocationId);
                return new DamageRequestDto(
                    r.Id,
                    r.ItemId,
                    item.Code,
                    item.NameEn,
                    item.NameAm,
                    r.LocationId,
                    loc.Code,
                    r.Quantity,
                    r.Reason,
                    r.PhotoFileId,
                    r.Status.ToString(),
                    r.RequestedBy,
                    UserNames.GetValueOrDefault(r.RequestedBy),
                    r.RequestedAt,
                    r.DecidedBy,
                    r.DecidedBy is { } d ? UserNames.GetValueOrDefault(d) : null,
                    r.DecidedAt,
                    r.DecisionNote,
                    r.MovementId);
            })
            .ToList();
        return Task.FromResult(list);
    }

    public Task AddTransferAsync(StockTransfer transfer, CancellationToken cancellationToken = default)
    {
        Transfers.Add(transfer);
        return Task.CompletedTask;
    }

    public Task<StockTransfer?> FindTransferByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Transfers.FirstOrDefault(t => t.Id == id));

    public Task<IReadOnlyList<StockTransferDto>> ListTransfersAsync(
        StockTransferStatus? status,
        string? locationCode,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<StockTransferDto> list = Transfers
            .Where(t => status is null || t.Status == status.Value)
            .Select(t =>
            {
                var item = Items.First(i => i.Id == t.ItemId);
                var fromLoc = Locations.First(l => l.Id == t.FromLocationId);
                var toLoc = Locations.First(l => l.Id == t.ToLocationId);
                return new StockTransferDto(
                    t.Id,
                    t.ItemId,
                    item.Code,
                    item.NameEn,
                    item.NameAm,
                    t.FromLocationId,
                    fromLoc.Code,
                    t.ToLocationId,
                    toLoc.Code,
                    t.Quantity,
                    t.Status.ToString(),
                    t.OutMovementId,
                    t.InMovementId,
                    t.CreatedBy,
                    t.CreatedAt,
                    t.ReceivedBy,
                    t.ReceivedAt);
            })
            .ToList();
        return Task.FromResult(list);
    }

    public Task AddCountAsync(StockCount count, CancellationToken cancellationToken = default)
    {
        Counts.Add(count);
        return Task.CompletedTask;
    }

    public Task<StockCount?> FindCountByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Counts.FirstOrDefault(c => c.Id == id));

    public Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, string> dict = userIds
            .Distinct()
            .Where(id => UserNames.ContainsKey(id))
            .ToDictionary(id => id, id => UserNames[id]);
        return Task.FromResult(dict);
    }
}

internal sealed class FakeNotificationRepository : INotificationRepository
{
    public List<Notification> Notifications { get; } = [];

    public List<Guid> RecipientIds { get; } = [];

    public List<Guid> ManagerRecipientIds { get; } = [];

    public List<Guid> ProductionCompletedRecipientIds { get; } = [];

    public List<Guid> ChequeBouncedRecipientIds { get; } = [];

    public Task AddRangeAsync(IEnumerable<Notification> notifications, CancellationToken cancellationToken = default)
    {
        Notifications.AddRange(notifications);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Notification>> ListForUserAsync(
        Guid userId,
        bool unreadOnly,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Notification> list = Notifications
            .Where(n => n.UserId == userId && (!unreadOnly || !n.IsRead))
            .OrderByDescending(n => n.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<Notification?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Notifications.FirstOrDefault(n => n.Id == id));

    public Task<int> MarkAllReadForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var n in Notifications.Where(n => n.UserId == userId && !n.IsRead))
        {
            n.MarkRead();
            count++;
        }

        return Task.FromResult(count);
    }

    public Task<IReadOnlyList<Guid>> GetAlertRecipientIdsAsync(
        int locationFloor,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(RecipientIds);

    public Task<IReadOnlyList<Guid>> GetManagerRecipientIdsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(ManagerRecipientIds);

    public Task<IReadOnlyList<Guid>> GetProductionCompletedRecipientIdsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(ProductionCompletedRecipientIds);

    public Task<IReadOnlyList<Guid>> GetChequeBouncedRecipientIdsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(ChequeBouncedRecipientIds);
}

internal sealed class FakeMaterialRepository(FakeOrderRepository orderRepo) : IMaterialRepository
{
    public List<MaterialRequirement> Requirements { get; } = [];

    public List<ClientMaterialReceipt> Receipts { get; } = [];

    public Task<IReadOnlyList<MaterialRequirement>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MaterialRequirement> list = Requirements
            .Where(r => r.OrderId == orderId)
            .ToList();
        return Task.FromResult(list);
    }

    public Task AddRangeAsync(
        IEnumerable<MaterialRequirement> requirements,
        CancellationToken cancellationToken = default)
    {
        Requirements.AddRange(requirements);
        return Task.CompletedTask;
    }

    public void RemoveRange(IEnumerable<MaterialRequirement> requirements)
    {
        var ids = requirements.Select(r => r.Id).ToHashSet();
        Requirements.RemoveAll(r => ids.Contains(r.Id));
    }

    public Task AddReceiptAsync(
        ClientMaterialReceipt receipt,
        CancellationToken cancellationToken = default)
    {
        Receipts.Add(receipt);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ShortageOrderEntry>> GetShortageOrdersNeedingItemAsync(
        Guid itemId,
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ShortageOrderEntry> list = orderRepo.Orders
            .Where(o => o.MaterialStatus == MaterialStatus.Shortage
                && Requirements.Any(r => r.OrderId == o.Id
                    && r.Source == MaterialSource.Taza
                    && r.ItemId == itemId
                    && r.LocationId == locationId
                    && r.ReservedQty < r.Quantity))
            .OrderBy(o => o.Deadline)
            .ThenBy(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Select(o => new ShortageOrderEntry(
                o,
                Requirements.Where(r => r.OrderId == o.Id).ToList()))
            .ToList();
        return Task.FromResult(list);
    }
}

internal sealed class FakeTicketRepository : ITicketRepository
{
    public List<ProductionTicket> Tickets { get; } = [];

    public List<ProductionOutput> Outputs { get; } = [];

    public Task<ProductionTicket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Tickets.FirstOrDefault(t => t.Id == id));

    public Task<IReadOnlyList<ProductionTicket>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ProductionTicket> list = Tickets
            .Where(t => t.OrderId == orderId)
            .OrderBy(t => t.Revision)
            .ThenBy(t => t.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<ProductionTicket>> ListAsync(
        int? floor,
        ProductionTicketStatus? status,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<ProductionTicket> query = Tickets;
        if (floor is { } f)
        {
            query = query.Where(t => t.Floor == f);
        }

        if (status is { } s)
        {
            query = query.Where(t => t.Status == s);
        }

        IReadOnlyList<ProductionTicket> list = query
            .OrderBy(t => t.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task AddAsync(ProductionTicket ticket, CancellationToken cancellationToken = default)
    {
        Tickets.Add(ticket);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<ProductionTicket> tickets, CancellationToken cancellationToken = default)
    {
        Tickets.AddRange(tickets);
        return Task.CompletedTask;
    }

    public Task AddOutputAsync(ProductionOutput output, CancellationToken cancellationToken = default)
    {
        Outputs.Add(output);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ProductionOutput>> GetOutputsByTicketIdsAsync(
        IReadOnlyCollection<Guid> ticketIds,
        CancellationToken cancellationToken = default)
    {
        var ids = ticketIds.ToHashSet();
        IReadOnlyList<ProductionOutput> list = Outputs
            .Where(o => ids.Contains(o.TicketId))
            .OrderByDescending(o => o.Date)
            .ThenByDescending(o => o.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }
}

internal sealed class FakeBillingRepository(FakeOrderRepository orderRepo) : IBillingRepository
{
    public List<Invoice> Invoices { get; } = [];

    public List<Payment> Payments { get; } = [];

    public List<ChequeEvent> ChequeEvents { get; } = [];

    public List<CreditAuthorization> CreditAuthorizations { get; } = [];

    public List<RefundDecision> RefundDecisions { get; } = [];

    public Task<IReadOnlyList<Invoice>> GetInvoicesByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Invoice> list = Invoices
            .Where(i => i.OrderId == orderId)
            .OrderBy(i => i.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<Payment>> GetPaymentsByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Payment> list = Payments
            .Where(p => p.OrderId == orderId)
            .OrderBy(p => p.CreatedAt)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<Payment?> GetPaymentByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Payments.FirstOrDefault(p => p.Id == paymentId));

    public Task<CreditAuthorization?> GetCreditByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(CreditAuthorizations.FirstOrDefault(c => c.OrderId == orderId));

    public Task<RefundDecision?> GetRefundDecisionByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(RefundDecisions.FirstOrDefault(r => r.OrderId == orderId));

    public Task<decimal> GetPaidAmountByOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var paid = Payments
            .Where(p => p.OrderId == orderId && PaymentRules.IsCountedPaid(p))
            .Sum(p => p.Amount);
        return Task.FromResult(paid);
    }

    public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default)
    {
        Invoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        Payments.Add(payment);
        ChequeEvents.AddRange(payment.ChequeEvents);
        return Task.CompletedTask;
    }

    public Task AddChequeEventAsync(ChequeEvent chequeEvent, CancellationToken cancellationToken = default)
    {
        ChequeEvents.Add(chequeEvent);
        return Task.CompletedTask;
    }

    public Task AddCreditAsync(CreditAuthorization credit, CancellationToken cancellationToken = default)
    {
        CreditAuthorizations.Add(credit);
        return Task.CompletedTask;
    }

    public Task AddRefundDecisionAsync(RefundDecision decision, CancellationToken cancellationToken = default)
    {
        RefundDecisions.Add(decision);
        return Task.CompletedTask;
    }

    public Task<decimal> GetClientCreditExposureAsync(
        Guid clientId,
        Guid? excludeOrderId = null,
        CancellationToken cancellationToken = default)
    {
        var exposure = 0m;
        foreach (var order in orderRepo.Orders.Where(o =>
                     o.ClientId == clientId
                     && o.Id != excludeOrderId
                     && o.PaymentStatus is PaymentStatus.CreditAuthorized or PaymentStatus.Overdue))
        {
            var paid = Payments
                .Where(p => p.OrderId == order.Id && PaymentRules.IsCountedPaid(p))
                .Sum(p => p.Amount);
            exposure += Math.Max(0m, order.TotalAmount - paid);
        }

        return Task.FromResult(exposure);
    }

    public Task<ClientBalanceSummary> GetClientBalanceSummaryAsync(
        Guid clientId,
        CancellationToken cancellationToken = default)
    {
        var clientOrders = orderRepo.Orders.Where(o => o.ClientId == clientId).ToList();
        var clientOrderIds = clientOrders.Select(o => o.Id).ToHashSet();

        var totalBilled = Invoices
            .Where(i => clientOrderIds.Contains(i.OrderId))
            .Sum(i => i.Amount);

        var totalPaid = Payments
            .Where(p => clientOrderIds.Contains(p.OrderId) && PaymentRules.IsCountedPaid(p))
            .Sum(p => p.Amount);

        var creditExposure = 0m;
        foreach (var order in clientOrders.Where(o =>
                     o.PaymentStatus is PaymentStatus.CreditAuthorized or PaymentStatus.Overdue))
        {
            var paid = Payments
                .Where(p => p.OrderId == order.Id && PaymentRules.IsCountedPaid(p))
                .Sum(p => p.Amount);
            creditExposure += Math.Max(0m, order.TotalAmount - paid);
        }

        return Task.FromResult(new ClientBalanceSummary(
            totalBilled,
            totalPaid,
            totalBilled - totalPaid,
            creditExposure));
    }

    public Task<IReadOnlyList<ReceivableRecord>> ListReceivablesAsync(
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var list = new List<ReceivableRecord>();
        foreach (var credit in CreditAuthorizations)
        {
            var order = orderRepo.Orders.FirstOrDefault(o => o.Id == credit.OrderId);
            if (order is null)
            {
                continue;
            }

            var payments = Payments.Where(p => p.OrderId == order.Id).ToList();
            var refund = RefundDecisions.FirstOrDefault(r => r.OrderId == order.Id);
            var summary = PaymentRules.Calculate(
                order.TotalAmount,
                order.Status,
                payments,
                credit,
                refund,
                today);

            if (summary.Balance <= 0m)
            {
                continue;
            }

            var clientName = orderRepo.ClientNames.GetValueOrDefault(order.ClientId, string.Empty);
            var isOverdue = credit.DueDate < today;

            list.Add(new ReceivableRecord(
                order.Id,
                order.OrderNo,
                order.ClientId,
                clientName,
                order.Status,
                isOverdue ? PaymentStatus.Overdue : summary.Status,
                credit.Amount,
                summary.Balance,
                credit.DueDate,
                isOverdue));
        }

        IReadOnlyList<ReceivableRecord> ordered = list
            .OrderBy(r => r.DueDate)
            .ThenBy(r => r.OrderNo, StringComparer.Ordinal)
            .ToList();
        return Task.FromResult(ordered);
    }
}
