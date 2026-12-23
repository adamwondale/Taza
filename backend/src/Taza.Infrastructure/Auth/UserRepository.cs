using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Taza.Application.Common.Auth;
using Taza.Domain.Common;
using Taza.Infrastructure.Persistence;

namespace Taza.Infrastructure.Auth;

internal sealed class UserRepository(
    TazaDbContext db,
    UserManager<TazaUser> manager,
    IPasswordHasher<TazaUser> passwordHasher,
    DummyPassword dummyPassword) : IUserRepository
{
    internal const string UsernameIndex = "user_name_index";
    internal const string PhoneIndex = "normalized_phone_number_index";

    public async Task<UserRecord?> FindByUserNameAsync(string userName, CancellationToken cancellationToken = default)
    {
        var normalized = manager.NormalizeName(userName);
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.NormalizedUserName == normalized, cancellationToken);
        return user is null ? null : ToRecord(user);
    }

    public async Task<UserRecord?> FindByLoginAsync(string login, CancellationToken cancellationToken = default)
    {
        var byName = await FindByUserNameAsync(login, cancellationToken);
        if (byName is not null || NormalizePhoneNumber(login) is not { } phone)
        {
            return byName;
        }

        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.NormalizedPhoneNumber == phone, cancellationToken);
        return user is null ? null : ToRecord(user);
    }

    public async Task<UserRecord?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        return user is null ? null : ToRecord(user);
    }

    public async Task<UserRecord?> FindByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Locking a user requires an active transaction.");
        }

        var users = await db.Users
            .FromSqlInterpolated($"SELECT * FROM asp_net_users WHERE id = {userId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var user = users.SingleOrDefault();
        return user is null ? null : ToRecord(user);
    }

    public async Task<bool> CheckPasswordAsync(
        UserRecord? user,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (user is not null && await db.Users.FindAsync([user.Id], cancellationToken) is { PasswordHash: { } hash } entity)
        {
            return passwordHasher.VerifyHashedPassword(entity, hash, password) != PasswordVerificationResult.Failed;
        }

        _ = passwordHasher.VerifyHashedPassword(dummyPassword.User, dummyPassword.Hash, password);
        return false;
    }

    public async Task<(IReadOnlyList<UserRecord> Items, int Total)> ListAsync(
        UserListFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{term}%";
            query = query.Where(user => EF.Functions.ILike(user.Name, pattern, "\\")
                || EF.Functions.ILike(user.UserName!, pattern, "\\")
                || (user.PhoneNumber != null && EF.Functions.ILike(user.PhoneNumber, pattern, "\\")));
        }

        if (filter.Role is { } role)
        {
            query = query.Where(user => user.Role == role);
        }

        if (filter.IsActive is { } isActive)
        {
            query = query.Where(user => user.IsActive == isActive);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(user => user.NormalizedUserName)
            .ThenBy(user => user.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);
        return (items.ConvertAll(ToRecord), total);
    }

    public async Task<Result<UserRecord>> CreateAsync(
        UserRecord user,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entity = new TazaUser { Id = user.Id, UserName = user.UserName };
        CopyEditableFields(user, entity);

        try
        {
            var result = await manager.CreateAsync(entity, password);
            return result.Succeeded
                ? Result.Success(ToRecord(entity))
                : Result.Failure<UserRecord>(MapIdentityError(result));
        }
        catch (DbUpdateException ex) when (UniqueField(ex) is not null)
        {
            db.Entry(entity).State = EntityState.Detached;
            return Result.Failure<UserRecord>(Duplicate(UniqueField(ex)!));
        }
    }

    public async Task<Result> UpdateAsync(UserRecord user, CancellationToken cancellationToken = default)
    {
        var entity = await db.Users.FindAsync([user.Id], cancellationToken);
        if (entity is null)
        {
            return Result.Failure(new DomainError("USER_NOT_FOUND", "User was not found."));
        }

        CopyEditableFields(user, entity);
        try
        {
            var result = await manager.UpdateAsync(entity);
            return result.Succeeded ? Result.Success() : Result.Failure(MapIdentityError(result));
        }
        catch (DbUpdateException ex) when (UniqueField(ex) is not null)
        {
            db.Entry(entity).State = EntityState.Detached;
            return Result.Failure(Duplicate(UniqueField(ex)!));
        }
    }

    public async Task<Result> ResetPasswordAsync(
        UserRecord user,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.Users.FindAsync([user.Id], cancellationToken);
        if (entity is null)
        {
            return Result.Failure(new DomainError("USER_NOT_FOUND", "User was not found."));
        }

        var token = await manager.GeneratePasswordResetTokenAsync(entity);
        var result = await manager.ResetPasswordAsync(entity, token, newPassword);
        if (!result.Succeeded)
        {
            return Result.Failure(MapIdentityError(result));
        }

        user.SecurityStamp = entity.SecurityStamp!;
        return Result.Success();
    }

    private static UserRecord ToRecord(TazaUser user) => new()
    {
        Id = user.Id,
        UserName = user.UserName!,
        Name = user.Name,
        Phone = user.PhoneNumber,
        Role = user.Role,
        Floor = user.Floor,
        Language = user.Language,
        CalendarPref = user.CalendarPref,
        IsActive = user.IsActive,
        SecurityStamp = user.SecurityStamp!,
        TelegramChatId = user.TelegramChatId,
        NotificationMutedTypes = [.. user.NotificationMutedTypes],
    };

    private static void CopyEditableFields(UserRecord source, TazaUser target)
    {
        target.Name = source.Name;
        target.PhoneNumber = source.Phone;
        target.NormalizedPhoneNumber = NormalizePhoneNumber(source.Phone);
        target.Role = source.Role;
        target.Floor = source.Floor;
        target.Language = source.Language;
        target.CalendarPref = source.CalendarPref;
        target.IsActive = source.IsActive;
        target.TelegramChatId = source.TelegramChatId;
        target.NotificationMutedTypes = [.. source.NotificationMutedTypes];
        if (!string.IsNullOrEmpty(source.SecurityStamp))
        {
            target.SecurityStamp = source.SecurityStamp;
        }
    }

    private static string? NormalizePhoneNumber(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        Span<char> digits = stackalloc char[15];
        var length = 0;
        foreach (var character in phone)
        {
            if (char.IsAsciiDigit(character) && length < digits.Length)
            {
                digits[length++] = character;
            }
            else if (character is not (' ' or '+' or '-' or '(' or ')' or '.'))
            {
                return null;
            }
        }

        return length switch
        {
            < 7 => null,
            10 when digits[0] == '0' => string.Concat("251", digits[1..length]),
            _ => new string(digits[..length]),
        };
    }

    private static string? UniqueField(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
            ? postgres.ConstraintName switch
            {
                UsernameIndex => "userName",
                PhoneIndex => "phone",
                _ => null,
            }
            : null;

    private static DomainError Duplicate(string field) => field == "userName"
        ? new DomainError("USER_DUPLICATE_USERNAME", "This username is already in use.")
        : new DomainError("VALIDATION_FAILED", "This phone number is already in use.",
            new Dictionary<string, string[]> { ["phone"] = ["This phone number is already in use."] });

    private static DomainError MapIdentityError(IdentityResult result)
    {
        if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return Duplicate("userName");
        }

        var errors = result.Errors
            .GroupBy(error => error.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "userName")
            .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
        return new DomainError("VALIDATION_FAILED", "User details failed validation.", errors);
    }
}

internal sealed class DummyPassword
{
    public DummyPassword(IOptions<PasswordHasherOptions> options)
    {
        var randomPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        Hash = new PasswordHasher<TazaUser>(options).HashPassword(User, randomPassword);
    }

    public TazaUser User { get; } = new();

    public string Hash { get; }
}
