using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Stock;
using Taza.Domain.Inventory;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class StockRepository(TazaDbContext db) : IStockRepository
{
    public Task<Item?> FindItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default) =>
        db.Items.AsNoTracking().SingleOrDefaultAsync(x => x.Id == itemId, cancellationToken);

    public Task<Item?> FindItemByCodeAsync(string itemCode, CancellationToken cancellationToken = default)
    {
        var normalized = itemCode.Trim().ToUpperInvariant();
        return db.Items.AsNoTracking().SingleOrDefaultAsync(x => x.Code == normalized, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, Item>> GetItemsByIdsAsync(
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken = default)
    {
        if (itemIds.Count == 0)
        {
            return new Dictionary<Guid, Item>();
        }

        return await db.Items
            .AsNoTracking()
            .Where(x => itemIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
    }

    public Task<Location?> FindLocationByCodeAsync(string locationCode, CancellationToken cancellationToken = default) =>
        db.Locations.AsNoTracking().SingleOrDefaultAsync(x => x.Code == locationCode, cancellationToken);

    public Task<Location?> FindLocationByIdAsync(Guid locationId, CancellationToken cancellationToken = default) =>
        db.Locations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == locationId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, Location>> GetLocationsByIdsAsync(
        IReadOnlyCollection<Guid> locationIds,
        CancellationToken cancellationToken = default)
    {
        if (locationIds.Count == 0)
        {
            return new Dictionary<Guid, Location>();
        }

        return await db.Locations
            .AsNoTracking()
            .Where(x => locationIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
    }

    public async Task<ItemLocation> LockOrCreateItemLocationAsync(
        Guid itemId,
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        var existing = await db.ItemLocations
            .FromSqlInterpolated(
                $"SELECT * FROM item_locations WHERE item_id = {itemId} AND location_id = {locationId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var newId = Guid.CreateVersion7();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO item_locations (id, item_id, location_id, reorder_level, on_hand, reserved) VALUES ({newId}, {itemId}, {locationId}, 0, 0, 0) ON CONFLICT (item_id, location_id) DO NOTHING",
            cancellationToken);

        return await db.ItemLocations
            .FromSqlInterpolated(
                $"SELECT * FROM item_locations WHERE item_id = {itemId} AND location_id = {locationId} FOR UPDATE")
            .SingleAsync(cancellationToken);
    }

    public async Task AddMovementAsync(StockMovement movement, CancellationToken cancellationToken = default) =>
        await db.StockMovements.AddAsync(movement, cancellationToken);

    public async Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(
        string? locationCode,
        string? itemQuery,
        StockState? state,
        CancellationToken cancellationToken = default)
    {
        var query =
            from il in db.ItemLocations.AsNoTracking()
            join i in db.Items.AsNoTracking() on il.ItemId equals i.Id
            join l in db.Locations.AsNoTracking() on il.LocationId equals l.Id
            select new { il, i, l };

        if (!string.IsNullOrWhiteSpace(locationCode))
        {
            query = query.Where(x => x.l.Code == locationCode);
        }

        if (!string.IsNullOrWhiteSpace(itemQuery))
        {
            var term = itemQuery.Trim().ToLowerInvariant();
            query = query.Where(x =>
                x.i.Code.ToLower().Contains(term)
                || x.i.NameEn.ToLower().Contains(term)
                || x.i.NameAm.ToLower().Contains(term));
        }

        var rows = await query
            .OrderBy(x => x.i.Code)
            .ThenBy(x => x.l.Floor)
            .ThenBy(x => x.l.Code)
            .ToListAsync(cancellationToken);

        var result = new List<StockBalanceDto>(rows.Count);
        foreach (var row in rows)
        {
            var available = row.il.OnHand - row.il.Reserved;
            var computedState = StockStateCalculator.Compute(available, row.il.ReorderLevel);
            if (state is not null && computedState != state.Value)
            {
                continue;
            }

            result.Add(new StockBalanceDto(
                row.i.Id,
                row.i.Code,
                row.i.NameEn,
                row.i.NameAm,
                row.i.Unit,
                row.l.Id,
                row.l.Code,
                row.l.NameEn,
                row.l.NameAm,
                row.il.OnHand,
                row.il.Reserved,
                available,
                row.il.ReorderLevel,
                computedState.ToString()));
        }

        return result;
    }

    public async Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(
        Guid? itemId,
        string? locationCode,
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var query =
            from m in db.StockMovements.AsNoTracking()
            join i in db.Items.AsNoTracking() on m.ItemId equals i.Id
            join l in db.Locations.AsNoTracking() on m.LocationId equals l.Id
            select new { m, i, l };

        if (itemId is { } filterItemId)
        {
            query = query.Where(x => x.m.ItemId == filterItemId);
        }

        if (!string.IsNullOrWhiteSpace(locationCode))
        {
            query = query.Where(x => x.l.Code == locationCode);
        }

        if (from is { } fromDate)
        {
            var fromOffset = new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(x => x.m.At >= fromOffset);
        }

        if (to is { } toDate)
        {
            var toOffset = new DateTimeOffset(toDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            query = query.Where(x => x.m.At <= toOffset);
        }

        return await query
            .OrderByDescending(x => x.m.At)
            .ThenByDescending(x => x.m.Id)
            .Select(x => new StockMovementDto(
                x.m.Id,
                x.m.ItemId,
                x.i.Code,
                x.i.NameEn,
                x.i.NameAm,
                x.m.LocationId,
                x.l.Code,
                x.m.Type.ToString(),
                x.m.Quantity,
                x.m.UnitCost,
                x.m.OrderId,
                x.m.Reference,
                x.m.Reason,
                x.m.SupplierId,
                x.m.ApprovedBy,
                x.m.MovementDate,
                x.m.At))
            .ToListAsync(cancellationToken);
    }

    public async Task AddDamageRequestAsync(DamageRequest request, CancellationToken cancellationToken = default) =>
        await db.DamageRequests.AddAsync(request, cancellationToken);

    public Task<DamageRequest?> FindDamageRequestByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.DamageRequests.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DamageRequestDto>> ListDamageRequestsAsync(
        DamageRequestStatus? status,
        string? locationCode,
        CancellationToken cancellationToken = default)
    {
        var query =
            from r in db.DamageRequests.AsNoTracking()
            join i in db.Items.AsNoTracking() on r.ItemId equals i.Id
            join l in db.Locations.AsNoTracking() on r.LocationId equals l.Id
            select new { r, i, l };

        if (status is { } filterStatus)
        {
            query = query.Where(x => x.r.Status == filterStatus);
        }

        if (!string.IsNullOrWhiteSpace(locationCode))
        {
            query = query.Where(x => x.l.Code == locationCode);
        }

        var rows = await query
            .OrderByDescending(x => x.r.RequestedAt)
            .ToListAsync(cancellationToken);

        var userIds = rows
            .SelectMany(x => x.r.DecidedBy is { } d ? new[] { x.r.RequestedBy, d } : [x.r.RequestedBy])
            .Distinct()
            .ToList();
        var userNames = await GetUserNamesAsync(userIds, cancellationToken);

        return rows
            .Select(x => new DamageRequestDto(
                x.r.Id,
                x.r.ItemId,
                x.i.Code,
                x.i.NameEn,
                x.i.NameAm,
                x.r.LocationId,
                x.l.Code,
                x.r.Quantity,
                x.r.Reason,
                x.r.PhotoFileId,
                x.r.Status.ToString(),
                x.r.RequestedBy,
                userNames.GetValueOrDefault(x.r.RequestedBy),
                x.r.RequestedAt,
                x.r.DecidedBy,
                x.r.DecidedBy is { } decidedBy ? userNames.GetValueOrDefault(decidedBy) : null,
                x.r.DecidedAt,
                x.r.DecisionNote,
                x.r.MovementId))
            .ToList();
    }

    public async Task AddTransferAsync(StockTransfer transfer, CancellationToken cancellationToken = default) =>
        await db.StockTransfers.AddAsync(transfer, cancellationToken);

    public Task<StockTransfer?> FindTransferByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.StockTransfers.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<StockTransferDto>> ListTransfersAsync(
        StockTransferStatus? status,
        string? locationCode,
        CancellationToken cancellationToken = default)
    {
        var query =
            from t in db.StockTransfers.AsNoTracking()
            join i in db.Items.AsNoTracking() on t.ItemId equals i.Id
            join fl in db.Locations.AsNoTracking() on t.FromLocationId equals fl.Id
            join tl in db.Locations.AsNoTracking() on t.ToLocationId equals tl.Id
            select new { t, i, fl, tl };

        if (status is { } filterStatus)
        {
            query = query.Where(x => x.t.Status == filterStatus);
        }

        if (!string.IsNullOrWhiteSpace(locationCode))
        {
            query = query.Where(x => x.fl.Code == locationCode || x.tl.Code == locationCode);
        }

        return await query
            .OrderByDescending(x => x.t.CreatedAt)
            .Select(x => new StockTransferDto(
                x.t.Id,
                x.t.ItemId,
                x.i.Code,
                x.i.NameEn,
                x.i.NameAm,
                x.t.FromLocationId,
                x.fl.Code,
                x.t.ToLocationId,
                x.tl.Code,
                x.t.Quantity,
                x.t.Status.ToString(),
                x.t.OutMovementId,
                x.t.InMovementId,
                x.t.CreatedBy,
                x.t.CreatedAt,
                x.t.ReceivedBy,
                x.t.ReceivedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task AddCountAsync(StockCount count, CancellationToken cancellationToken = default) =>
        await db.StockCounts.AddAsync(count, cancellationToken);

    public Task<StockCount?> FindCountByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.StockCounts
            .AsNoTracking()
            .Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.Users
            .AsNoTracking()
            .Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);
    }
}
