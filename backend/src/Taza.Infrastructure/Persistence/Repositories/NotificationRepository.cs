using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Notifications;
using Taza.Domain.Notifications;
using Taza.Domain.Users;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class NotificationRepository(TazaDbContext db) : INotificationRepository
{
    public async Task AddRangeAsync(
        IEnumerable<Notification> notifications,
        CancellationToken cancellationToken = default) =>
        await db.Notifications.AddRangeAsync(notifications, cancellationToken);

    public async Task<IReadOnlyList<Notification>> ListForUserAsync(
        Guid userId,
        bool unreadOnly,
        CancellationToken cancellationToken = default)
    {
        var query = db.Notifications
            .AsNoTracking()
            .Where(x => x.UserId == userId);

        if (unreadOnly)
        {
            query = query.Where(x => !x.IsRead);
        }

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Notification?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Notifications.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<int> MarkAllReadForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var unread = await db.Notifications
            .Where(x => x.UserId == userId && !x.IsRead)
            .ToListAsync(cancellationToken);

        foreach (var item in unread)
        {
            item.MarkRead();
        }

        return unread.Count;
    }

    public async Task<IReadOnlyList<Guid>> GetAlertRecipientIdsAsync(
        int locationFloor,
        CancellationToken cancellationToken = default) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && (
                u.Role == Role.SecondManager
                || u.Role == Role.FirstManager
                || (u.Role == Role.PrintLead && locationFloor == FloorRules.PrintingFloor)
                || (u.Role == Role.GarmentLead && locationFloor == FloorRules.GarmentFloor)))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetManagerRecipientIdsAsync(
        CancellationToken cancellationToken = default) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && (u.Role == Role.SecondManager || u.Role == Role.FirstManager))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetProductionCompletedRecipientIdsAsync(
        CancellationToken cancellationToken = default) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && (
                u.Role == Role.SecondManager
                || u.Role == Role.FirstManager
                || u.Role == Role.Accountant))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetChequeBouncedRecipientIdsAsync(
        CancellationToken cancellationToken = default) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && (
                u.Role == Role.Accountant
                || u.Role == Role.SecondManager))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
}
