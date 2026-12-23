using Taza.Application.Features.Notifications;
using Taza.Application.Features.Stock;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Materials;

public sealed class MaterialAllocator(
    IMaterialRepository materials,
    IStockRepository stock,
    INotificationRepository notifications,
    NotificationDispatcher? notificationDispatcher = null)
{
    public async Task<Result<IReadOnlyList<MaterialRequirement>>> ReconcileOrderAsync(
        Order order,
        IReadOnlyList<MaterialLineInput> inputs,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var existingLines = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var existingById = existingLines.ToDictionary(l => l.Id);
        var previousStatus = order.MaterialStatus;

        var defaultLocationCode = order.Category == OrderCategory.Garment
            ? Location.Store6F
            : Location.Store2F;
        var defaultLocation = await stock.FindLocationByCodeAsync(defaultLocationCode, cancellationToken);
        var store2F = defaultLocationCode == Location.Store2F
            ? defaultLocation
            : await stock.FindLocationByCodeAsync(Location.Store2F, cancellationToken);
        var store6F = defaultLocationCode == Location.Store6F
            ? defaultLocation
            : await stock.FindLocationByCodeAsync(Location.Store6F, cancellationToken);

        var orderLinesById = order.Lines.ToDictionary(l => l.Id);
        var matchedIds = new HashSet<Guid>();
        var plannedReleases = new List<(Guid ItemId, Guid LocationId, decimal Quantity, string Reason)>();
        var targetLines = new List<MaterialRequirement>();
        var newlyAdded = new List<MaterialRequirement>();

        foreach (var input in inputs)
        {
            Guid? targetLocationId = null;
            if (input.Source == MaterialSource.Taza)
            {
                var location = ResolveLocation(orderLinesById, input.OrderLineId, store2F, store6F, defaultLocation);
                if (location is null)
                {
                    return Result.Failure<IReadOnlyList<MaterialRequirement>>(
                        new DomainError("NOT_FOUND", "Target store location was not found."));
                }

                targetLocationId = location.Id;
            }

            if (input.Id is { } existingId && existingById.TryGetValue(existingId, out var existing))
            {
                matchedIds.Add(existingId);

                var wasTaza = existing.Source == MaterialSource.Taza
                    && existing.ItemId is not null
                    && existing.LocationId is not null;
                var sourceOrTargetChanged = wasTaza && (
                    input.Source != MaterialSource.Taza
                    || existing.ItemId != input.ItemId
                    || existing.LocationId != targetLocationId);

                if (sourceOrTargetChanged && existing.ReservedQty > 0m)
                {
                    plannedReleases.Add((existing.ItemId!.Value, existing.LocationId!.Value, existing.ReservedQty, "Material line changed"));
                    existing.ApplyReservedQty(0m);
                }

                var updated = existing.UpdateSpecification(
                    input.OrderLineId,
                    input.Source == MaterialSource.Taza ? input.ItemId : null,
                    targetLocationId,
                    input.Description,
                    input.Quantity,
                    input.Unit,
                    input.Source,
                    input.Stage);

                if (!updated.IsSuccess)
                {
                    return Result.Failure<IReadOnlyList<MaterialRequirement>>(updated.Error!);
                }

                targetLines.Add(existing);
            }
            else
            {
                var created = MaterialRequirement.Create(
                    order.Id,
                    input.OrderLineId,
                    input.Source == MaterialSource.Taza ? input.ItemId : null,
                    targetLocationId,
                    input.Description,
                    input.Quantity,
                    input.Unit,
                    input.Source,
                    input.Stage);

                if (!created.IsSuccess)
                {
                    return Result.Failure<IReadOnlyList<MaterialRequirement>>(created.Error!);
                }

                newlyAdded.Add(created.Value);
                targetLines.Add(created.Value);
            }
        }

        var removedLines = existingLines.Where(l => !matchedIds.Contains(l.Id)).ToList();
        foreach (var removed in removedLines)
        {
            if (removed.Source == MaterialSource.Taza
                && removed.ItemId is { } itemId
                && removed.LocationId is { } locationId
                && removed.ReservedQty > 0m)
            {
                plannedReleases.Add((itemId, locationId, removed.ReservedQty, "Material line removed"));
                removed.ApplyReservedQty(0m);
            }
        }

        foreach (var line in targetLines)
        {
            if (line.Source == MaterialSource.Taza
                && line.ItemId is { } itemId
                && line.LocationId is { } locationId
                && line.ReservedQty > line.Quantity)
            {
                var releaseQty = line.ReservedQty - line.Quantity;
                plannedReleases.Add((itemId, locationId, releaseQty, "Material quantity reduced"));
                line.ApplyReservedQty(line.Quantity);
            }
        }

        // Collect all distinct (ItemId, LocationId) pairs requiring locks (Client lines are excluded)
        var lockKeys = new HashSet<(Guid ItemId, Guid LocationId)>();
        foreach (var release in plannedReleases)
        {
            lockKeys.Add((release.ItemId, release.LocationId));
        }

        foreach (var line in targetLines)
        {
            if (line.Source == MaterialSource.Taza && line.ItemId is { } itemId && line.LocationId is { } locationId)
            {
                lockKeys.Add((itemId, locationId));
            }
        }

        // Lock strictly in ascending (ItemId, LocationId) order to prevent deadlocks
        var lockedLocations = new Dictionary<(Guid ItemId, Guid LocationId), ItemLocation>();
        foreach (var key in lockKeys.OrderBy(k => k.ItemId).ThenBy(k => k.LocationId))
        {
            lockedLocations[key] = await stock.LockOrCreateItemLocationAsync(key.ItemId, key.LocationId, cancellationToken);
        }

        var itemsById = lockKeys.Count == 0
            ? new Dictionary<Guid, Item>()
            : await stock.GetItemsByIdsAsync(lockKeys.Select(k => k.ItemId).Distinct().ToList(), cancellationToken);
        var locationsById = lockKeys.Count == 0
            ? new Dictionary<Guid, Location>()
            : await stock.GetLocationsByIdsAsync(lockKeys.Select(k => k.LocationId).Distinct().ToList(), cancellationToken);

        // Execute ALL releases first so freed stock is immediately available for reserves
        foreach (var release in plannedReleases)
        {
            var itemLoc = lockedLocations[(release.ItemId, release.LocationId)];
            var item = itemsById[release.ItemId];
            var location = locationsById[release.LocationId];
            var posted = StockLedger.Post(
                itemLoc,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: location.Code,
                    Type: StockMovementType.Release,
                    Quantity: release.Quantity,
                    At: now,
                    OrderId: order.Id,
                    Reference: order.OrderNo,
                    Reason: release.Reason,
                    ApprovedBy: actorId));

            if (!posted.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<MaterialRequirement>>(posted.Error!);
            }

            await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
        }

        // Reserve min(needed - reserved, available) for Taza lines
        var shortageDetails = new List<(string ItemCode, decimal Missing, string Unit)>();
        foreach (var line in targetLines)
        {
            if (line.Source != MaterialSource.Taza || line.ItemId is not { } itemId || line.LocationId is not { } locationId)
            {
                continue;
            }

            var itemLoc = lockedLocations[(itemId, locationId)];
            var item = itemsById[itemId];
            var location = locationsById[locationId];
            var needed = line.Quantity - line.ReservedQty;
            if (needed > 0m)
            {
                var toReserve = Math.Min(needed, itemLoc.Available);
                if (toReserve > 0m)
                {
                    var posted = StockLedger.Post(
                        itemLoc,
                        new StockPostRequest(
                            ItemCode: item.Code,
                            LocationCode: location.Code,
                            Type: StockMovementType.Reserve,
                            Quantity: toReserve,
                            At: now,
                            OrderId: order.Id,
                            Reference: order.OrderNo,
                            ApprovedBy: actorId));

                    if (!posted.IsSuccess)
                    {
                        return Result.Failure<IReadOnlyList<MaterialRequirement>>(posted.Error!);
                    }

                    line.ApplyReservedQty(line.ReservedQty + toReserve);
                    await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
                    await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
                }

                if (line.ReservedQty < line.Quantity)
                {
                    shortageDetails.Add((item.Code, line.Quantity - line.ReservedQty, line.Unit));
                }
            }
        }

        if (removedLines.Count > 0)
        {
            materials.RemoveRange(removedLines);
        }

        if (newlyAdded.Count > 0)
        {
            await materials.AddRangeAsync(newlyAdded, cancellationToken);
        }

        var newStatus = MaterialStatusCalculator.Compute(targetLines);
        order.SetMaterialStatus(newStatus);

        if (previousStatus != MaterialStatus.Shortage && newStatus == MaterialStatus.Shortage && shortageDetails.Count > 0)
        {
            await PersistShortageAlertsAsync(order, shortageDetails, now, cancellationToken);
        }

        return Result.Success<IReadOnlyList<MaterialRequirement>>(targetLines);
    }

    public async Task AutoCompleteShortageOrdersAsync(
        Item item,
        Location location,
        ItemLocation lockedItemLocation,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (lockedItemLocation.Available <= 0m)
        {
            return;
        }

        var entries = await materials.GetShortageOrdersNeedingItemAsync(item.Id, location.Id, cancellationToken);
        foreach (var entry in entries)
        {
            if (lockedItemLocation.Available <= 0m)
            {
                break;
            }

            foreach (var line in entry.AllOrderLines)
            {
                if (lockedItemLocation.Available <= 0m)
                {
                    break;
                }

                if (line.Source != MaterialSource.Taza
                    || line.ItemId != item.Id
                    || line.LocationId != location.Id
                    || line.ReservedQty >= line.Quantity)
                {
                    continue;
                }

                var toReserve = Math.Min(line.Quantity - line.ReservedQty, lockedItemLocation.Available);
                if (toReserve <= 0m)
                {
                    continue;
                }

                var posted = StockLedger.Post(
                    lockedItemLocation,
                    new StockPostRequest(
                        ItemCode: item.Code,
                        LocationCode: location.Code,
                        Type: StockMovementType.Reserve,
                        Quantity: toReserve,
                        At: now,
                        OrderId: entry.Order.Id,
                        Reference: entry.Order.OrderNo,
                        Reason: "Auto-allocated after stock in",
                        ApprovedBy: actorId));

                if (!posted.IsSuccess)
                {
                    continue;
                }

                line.ApplyReservedQty(line.ReservedQty + toReserve);
                await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
                await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
            }

            entry.Order.SetMaterialStatus(MaterialStatusCalculator.Compute(entry.AllOrderLines));
        }
    }

    public async Task ReleaseAllForOrderAsync(
        Order order,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var lines = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var openLines = lines
            .Where(l => l.Source == MaterialSource.Taza && l.ItemId is not null && l.LocationId is not null && l.ReservedQty > 0m)
            .ToList();

        if (openLines.Count == 0)
        {
            return;
        }

        var lockKeys = openLines
            .Select(l => (ItemId: l.ItemId!.Value, LocationId: l.LocationId!.Value))
            .Distinct()
            .OrderBy(k => k.ItemId)
            .ThenBy(k => k.LocationId)
            .ToList();

        var lockedLocations = new Dictionary<(Guid ItemId, Guid LocationId), ItemLocation>();
        foreach (var key in lockKeys)
        {
            lockedLocations[key] = await stock.LockOrCreateItemLocationAsync(key.ItemId, key.LocationId, cancellationToken);
        }

        var itemsById = await stock.GetItemsByIdsAsync(lockKeys.Select(k => k.ItemId).Distinct().ToList(), cancellationToken);
        var locationsById = await stock.GetLocationsByIdsAsync(lockKeys.Select(k => k.LocationId).Distinct().ToList(), cancellationToken);

        foreach (var line in openLines)
        {
            var key = (ItemId: line.ItemId!.Value, LocationId: line.LocationId!.Value);
            var itemLoc = lockedLocations[key];
            var item = itemsById[key.ItemId];
            var location = locationsById[key.LocationId];
            var posted = StockLedger.Post(
                itemLoc,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: location.Code,
                    Type: StockMovementType.Release,
                    Quantity: line.ReservedQty,
                    At: now,
                    OrderId: order.Id,
                    Reference: order.OrderNo,
                    Reason: "Order cancelled",
                    ApprovedBy: actorId));

            if (!posted.IsSuccess)
            {
                continue;
            }

            line.ApplyReservedQty(0m);
            await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
        }

        order.SetMaterialStatus(MaterialStatusCalculator.Compute(lines));
    }

    public async Task<Result<IReadOnlyList<StockMovement>>> IssueSampleMaterialsAsync(
        Order order,
        Guid? orderLineId,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var allLines = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var pendingLines = allLines
            .Where(l => l.Source == MaterialSource.Taza
                && l.Stage == MaterialStage.Sample
                && l.ItemId is not null
                && l.LocationId is not null
                && l.OrderLineId == orderLineId
                && l.Quantity - l.IssuedQty > 0m)
            .ToList();

        if (pendingLines.Count == 0)
        {
            return Result.Success<IReadOnlyList<StockMovement>>([]);
        }

        // Lock distinct (ItemId, LocationId) pairs in strictly ascending order to prevent deadlocks
        var lockKeys = pendingLines
            .Select(l => (ItemId: l.ItemId!.Value, LocationId: l.LocationId!.Value))
            .Distinct()
            .OrderBy(k => k.ItemId)
            .ThenBy(k => k.LocationId)
            .ToList();

        var lockedLocations = new Dictionary<(Guid ItemId, Guid LocationId), ItemLocation>();
        foreach (var key in lockKeys)
        {
            lockedLocations[key] = await stock.LockOrCreateItemLocationAsync(key.ItemId, key.LocationId, cancellationToken);
        }

        var itemsById = await stock.GetItemsByIdsAsync(lockKeys.Select(k => k.ItemId).Distinct().ToList(), cancellationToken);
        var locationsById = await stock.GetLocationsByIdsAsync(lockKeys.Select(k => k.LocationId).Distinct().ToList(), cancellationToken);

        var movements = new List<StockMovement>();
        foreach (var line in pendingLines)
        {
            var toIssue = line.Quantity - line.IssuedQty;
            if (toIssue <= 0m)
            {
                continue;
            }

            var key = (ItemId: line.ItemId!.Value, LocationId: line.LocationId!.Value);
            var itemLoc = lockedLocations[key];
            var item = itemsById[key.ItemId];
            var location = locationsById[key.LocationId];
            var posted = StockLedger.Post(
                itemLoc,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: location.Code,
                    Type: StockMovementType.Issue,
                    Quantity: toIssue,
                    At: now,
                    OrderId: order.Id,
                    Reference: order.OrderNo,
                    Reason: "Sample material issued",
                    ApprovedBy: actorId));

            if (!posted.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(posted.Error!);
            }

            var applied = line.ApplyIssuedQty(line.IssuedQty + toIssue, Math.Max(0m, line.ReservedQty - toIssue));
            if (!applied.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(applied.Error!);
            }

            movements.Add(posted.Value.Movement);
            await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
        }

        return Result.Success<IReadOnlyList<StockMovement>>(movements);
    }

    public async Task<Result<IReadOnlyList<StockMovement>>> IssueProductionMaterialsAsync(
        Order order,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var allLines = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var pendingLines = allLines
            .Where(l => l.Source == MaterialSource.Taza
                && l.Stage == MaterialStage.Production
                && l.ItemId is not null
                && l.LocationId is not null
                && l.ReservedQty > 0m)
            .ToList();

        if (pendingLines.Count == 0)
        {
            return Result.Success<IReadOnlyList<StockMovement>>([]);
        }

        // Lock distinct (ItemId, LocationId) pairs in strictly ascending order to prevent deadlocks
        var lockKeys = pendingLines
            .Select(l => (ItemId: l.ItemId!.Value, LocationId: l.LocationId!.Value))
            .Distinct()
            .OrderBy(k => k.ItemId)
            .ThenBy(k => k.LocationId)
            .ToList();

        var lockedLocations = new Dictionary<(Guid ItemId, Guid LocationId), ItemLocation>();
        foreach (var key in lockKeys)
        {
            lockedLocations[key] = await stock.LockOrCreateItemLocationAsync(key.ItemId, key.LocationId, cancellationToken);
        }

        var itemsById = await stock.GetItemsByIdsAsync(lockKeys.Select(k => k.ItemId).Distinct().ToList(), cancellationToken);
        var locationsById = await stock.GetLocationsByIdsAsync(lockKeys.Select(k => k.LocationId).Distinct().ToList(), cancellationToken);

        var movements = new List<StockMovement>();
        foreach (var line in pendingLines)
        {
            var toIssue = line.ReservedQty;
            if (toIssue <= 0m)
            {
                continue;
            }

            var key = (ItemId: line.ItemId!.Value, LocationId: line.LocationId!.Value);
            var itemLoc = lockedLocations[key];
            var item = itemsById[key.ItemId];
            var location = locationsById[key.LocationId];
            var posted = StockLedger.Post(
                itemLoc,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: location.Code,
                    Type: StockMovementType.Issue,
                    Quantity: toIssue,
                    At: now,
                    OrderId: order.Id,
                    Reference: order.OrderNo,
                    Reason: "Mass production material issued",
                    ApprovedBy: actorId));

            if (!posted.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(posted.Error!);
            }

            var applied = line.ApplyIssuedQty(line.IssuedQty + toIssue, Math.Max(0m, line.ReservedQty - toIssue));
            if (!applied.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(applied.Error!);
            }

            movements.Add(posted.Value.Movement);
            await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
        }

        return Result.Success<IReadOnlyList<StockMovement>>(movements);
    }

    public async Task<Result<IReadOnlyList<StockMovement>>> PostCompletionAdjustmentsAsync(
        Order order,
        IReadOnlyList<MaterialAdjustmentInput> extraIssued,
        IReadOnlyList<MaterialAdjustmentInput> returned,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (extraIssued.Count == 0 && returned.Count == 0)
        {
            return Result.Success<IReadOnlyList<StockMovement>>([]);
        }

        foreach (var entry in extraIssued.Concat(returned))
        {
            if (entry.Quantity <= 0m)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(new DomainError(
                    "VALIDATION_FAILED",
                    "Adjustment quantity must be greater than zero."));
            }
        }

        var linesById = (await materials.GetByOrderIdAsync(order.Id, cancellationToken))
            .ToDictionary(l => l.Id);

        var resolvedEntries = new List<(MaterialRequirement Line, MaterialAdjustmentInput Input, bool IsReturn)>();
        foreach (var entry in extraIssued)
        {
            if (!linesById.TryGetValue(entry.MaterialRequirementId, out var line)
                || line.Source != MaterialSource.Taza
                || line.ItemId is null
                || line.LocationId is null)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(new DomainError(
                    "VALIDATION_FAILED",
                    "Adjustment references an invalid or non-Taza material line."));
            }

            resolvedEntries.Add((line, entry, false));
        }

        foreach (var entry in returned)
        {
            if (!linesById.TryGetValue(entry.MaterialRequirementId, out var line)
                || line.Source != MaterialSource.Taza
                || line.ItemId is null
                || line.LocationId is null)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(new DomainError(
                    "VALIDATION_FAILED",
                    "Adjustment references an invalid or non-Taza material line."));
            }

            resolvedEntries.Add((line, entry, true));
        }

        var lockKeys = resolvedEntries
            .Select(e => (ItemId: e.Line.ItemId!.Value, LocationId: e.Line.LocationId!.Value))
            .Distinct()
            .OrderBy(k => k.ItemId)
            .ThenBy(k => k.LocationId)
            .ToList();

        var lockedLocations = new Dictionary<(Guid ItemId, Guid LocationId), ItemLocation>();
        foreach (var key in lockKeys)
        {
            lockedLocations[key] = await stock.LockOrCreateItemLocationAsync(key.ItemId, key.LocationId, cancellationToken);
        }

        var itemsById = await stock.GetItemsByIdsAsync(lockKeys.Select(k => k.ItemId).Distinct().ToList(), cancellationToken);
        var locationsById = await stock.GetLocationsByIdsAsync(lockKeys.Select(k => k.LocationId).Distinct().ToList(), cancellationToken);

        var movements = new List<StockMovement>();
        foreach (var (line, input, isReturn) in resolvedEntries)
        {
            var key = (ItemId: line.ItemId!.Value, LocationId: line.LocationId!.Value);
            var itemLoc = lockedLocations[key];
            var item = itemsById[key.ItemId];
            var location = locationsById[key.LocationId];
            var movementType = isReturn ? StockMovementType.Return : StockMovementType.Issue;
            var defaultReason = isReturn ? "Material returned on completion" : "Extra material issued on completion";

            var posted = StockLedger.Post(
                itemLoc,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: location.Code,
                    Type: movementType,
                    Quantity: input.Quantity,
                    At: now,
                    OrderId: order.Id,
                    Reference: order.OrderNo,
                    Reason: string.IsNullOrWhiteSpace(input.Notes) ? defaultReason : input.Notes.Trim(),
                    ApprovedBy: actorId));

            if (!posted.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(posted.Error!);
            }

            var applied = isReturn
                ? line.ApplyReturnedQty(line.ReturnedQty + input.Quantity)
                : line.ApplyIssuedQty(line.IssuedQty + input.Quantity, Math.Max(0m, line.ReservedQty - input.Quantity));
            if (!applied.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<StockMovement>>(applied.Error!);
            }

            movements.Add(posted.Value.Movement);
            await stock.AddMovementAsync(posted.Value.Movement, cancellationToken);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, cancellationToken);
        }

        return Result.Success<IReadOnlyList<StockMovement>>(movements);
    }

    private async Task PersistShortageAlertsAsync(
        Order order,
        IReadOnlyList<(string ItemCode, decimal Missing, string Unit)> shortages,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (notificationDispatcher is not null)
        {
            foreach (var (itemCode, missing, unit) in shortages)
            {
                var body = $"Shortage on {order.OrderNo}: {itemCode} missing {missing:0.###} {unit}.";
                await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.MaterialShortage,
                        new RecipientContext(OrderFloor: order.Category == OrderCategory.Garment ? 6 : 2),
                        new NotificationTemplateContext(
                            OrderId: order.Id,
                            OrderNo: order.OrderNo,
                            ItemCode: itemCode,
                            Detail: body),
                        EntityType: "order",
                        EntityId: order.Id,
                        PersistInAppImmediately: true),
                    cancellationToken);
            }

            return;
        }

        var recipientIds = await notifications.GetManagerRecipientIdsAsync(cancellationToken);
        if (recipientIds.Count == 0)
        {
            return;
        }

        var records = new List<Notification>();
        foreach (var (itemCode, missing, unit) in shortages)
        {
            var title = $"Shortage {itemCode}";
            var body = $"Shortage on {order.OrderNo}: {itemCode} missing {missing:0.###} {unit}.";
            foreach (var userId in recipientIds.Distinct())
            {
                records.Add(Notification.Create(
                    userId,
                    "material_shortage",
                    title,
                    body,
                    entityType: "order",
                    entityId: order.Id,
                    createdAt: now));
            }
        }

        await notifications.AddRangeAsync(records, cancellationToken);
    }

    private static Location? ResolveLocation(
        IReadOnlyDictionary<Guid, OrderLine> orderLinesById,
        Guid? orderLineId,
        Location? store2F,
        Location? store6F,
        Location? defaultLocation)
    {
        if (orderLineId is { } id && orderLinesById.TryGetValue(id, out var orderLine))
        {
            return orderLine.Kind == OrderLineKind.Garment ? store6F : store2F;
        }

        return defaultLocation;
    }
}
