using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Taza.Domain.Audit;
using Taza.Domain.Notifications;
using Taza.Infrastructure.Auth;

namespace Taza.Infrastructure.Persistence.Interceptors;

public sealed class AuditSaveChangesInterceptor(
    TimeProvider timeProvider,
    Func<Guid?> resolveUserId) : SaveChangesInterceptor
{
    private const string Redacted = "[REDACTED]";

    private static readonly HashSet<Type> SkippedEntityTypes =
    [
        typeof(AuditLog),
        typeof(RefreshToken),
        typeof(TelegramLinkToken),
        typeof(IdentityUserToken<Guid>),
        typeof(IdentityUserLogin<Guid>),
        typeof(NotificationOutbox),
    ];

    private static readonly string[] SensitiveTokens =
    [
        "passwordhash",
        "securitystamp",
        "concurrencystamp",
        "tokenhash",
        "refreshtoken",
        "secret",
        "codehash",
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private bool _isWritingAudit;

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        AppendAuditEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AppendAuditEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public IReadOnlyList<AuditLog> BuildAuditLogs(
        ChangeTracker changeTracker,
        Guid? userId,
        DateTimeOffset now)
    {
        var logs = new List<AuditLog>();

        foreach (var entry in changeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            if (SkippedEntityTypes.Contains(entry.Metadata.ClrType))
            {
                continue;
            }

            var entityName = entry.Metadata.ClrType.Name;
            var entityId = ResolveEntityId(entry);
            var action = entry.State.ToString();

            string? oldJson = null;
            string? newJson = null;

            if (entry.State == EntityState.Added)
            {
                var values = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var prop in entry.Properties)
                {
                    if (prop.Metadata.IsShadowProperty())
                    {
                        continue;
                    }

                    values[prop.Metadata.Name] = Sanitize(prop.Metadata.Name, prop.CurrentValue);
                }

                if (values.Count == 0)
                {
                    continue;
                }

                newJson = JsonSerializer.Serialize(values, JsonOptions);
            }
            else if (entry.State == EntityState.Deleted)
            {
                var values = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var prop in entry.Properties)
                {
                    if (prop.Metadata.IsShadowProperty())
                    {
                        continue;
                    }

                    values[prop.Metadata.Name] = Sanitize(prop.Metadata.Name, prop.OriginalValue);
                }

                if (values.Count == 0)
                {
                    continue;
                }

                oldJson = JsonSerializer.Serialize(values, JsonOptions);
            }
            else
            {
                var oldValues = new Dictionary<string, object?>(StringComparer.Ordinal);
                var newValues = new Dictionary<string, object?>(StringComparer.Ordinal);

                foreach (var prop in entry.Properties)
                {
                    if (prop.Metadata.IsShadowProperty() || !prop.IsModified)
                    {
                        continue;
                    }

                    if (Equals(prop.OriginalValue, prop.CurrentValue))
                    {
                        continue;
                    }

                    oldValues[prop.Metadata.Name] = Sanitize(prop.Metadata.Name, prop.OriginalValue);
                    newValues[prop.Metadata.Name] = Sanitize(prop.Metadata.Name, prop.CurrentValue);
                }

                if (newValues.Count == 0)
                {
                    continue;
                }

                oldJson = JsonSerializer.Serialize(oldValues, JsonOptions);
                newJson = JsonSerializer.Serialize(newValues, JsonOptions);
            }

            var created = AuditLog.Create(
                userId,
                entityName,
                entityId,
                action,
                oldJson,
                newJson,
                now);

            if (created.IsSuccess)
            {
                logs.Add(created.Value);
            }
        }

        return logs;
    }

    private void AppendAuditEntries(DbContext? context)
    {
        if (context is null || _isWritingAudit)
        {
            return;
        }

        _isWritingAudit = true;
        try
        {
            var logs = BuildAuditLogs(context.ChangeTracker, resolveUserId(), timeProvider.GetUtcNow());
            if (logs.Count > 0)
            {
                context.Set<AuditLog>().AddRange(logs);
            }
        }
        finally
        {
            _isWritingAudit = false;
        }
    }

    private static string ResolveEntityId(EntityEntry entry)
    {
        var pk = entry.Metadata.FindPrimaryKey();
        if (pk is null || pk.Properties.Count == 0)
        {
            return "unknown";
        }

        var parts = pk.Properties.Select(p =>
        {
            var val = entry.Property(p.Name).CurrentValue ?? entry.Property(p.Name).OriginalValue;
            return val?.ToString() ?? "null";
        });

        return string.Join(":", parts);
    }

    private static object? Sanitize(string propertyName, object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (IsSensitiveProperty(propertyName))
        {
            return Redacted;
        }

        return value;
    }

    private static bool IsSensitiveProperty(string propertyName)
    {
        var lower = propertyName.ToLowerInvariant();
        if (lower == "token")
        {
            return true;
        }

        foreach (var token in SensitiveTokens)
        {
            if (lower.Contains(token, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
