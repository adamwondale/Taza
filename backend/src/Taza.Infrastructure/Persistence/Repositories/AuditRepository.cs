using Microsoft.EntityFrameworkCore;
using Taza.Application.Common.Interfaces;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class AuditRepository(TazaDbContext db) : IAuditRepository
{
    public async Task<(IReadOnlyList<AuditLogDto> Items, int Total)> ListAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = db.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
        {
            var entity = filter.EntityName.Trim();
            query = query.Where(x => x.EntityName == entity);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityId))
        {
            var entityId = filter.EntityId.Trim();
            query = query.Where(x => x.EntityId == entityId);
        }

        if (filter.UserId is { } userId)
        {
            query = query.Where(x => x.UserId == userId);
        }

        if (filter.From is { } from)
        {
            query = query.Where(x => x.At >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(x => x.At <= to);
        }

        var total = await query.CountAsync(cancellationToken);
        var logs = await query
            .OrderByDescending(x => x.At)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        var userIds = logs
            .Where(x => x.UserId is not null)
            .Select(x => x.UserId!.Value)
            .Distinct()
            .ToArray();

        var userNames = userIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(
                    u => u.Id,
                    u => string.IsNullOrWhiteSpace(u.Name) ? (u.UserName ?? u.Id.ToString()) : u.Name,
                    cancellationToken);

        var items = logs
            .Select(x => new AuditLogDto(
                x.Id,
                x.UserId,
                x.UserId is { } uid && userNames.TryGetValue(uid, out var name) ? name : null,
                x.EntityName,
                x.EntityId,
                x.Action,
                x.OldValuesJson,
                x.NewValuesJson,
                x.At))
            .ToList();

        return (items, total);
    }
}
