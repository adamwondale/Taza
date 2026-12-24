using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Notifications;

namespace Taza.Application.Features.Stock;

internal static class StockErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to perform this stock action.");

    public static DomainError NotFound(string message = "Stock record was not found.") =>
        new("NOT_FOUND", message);
}

internal static class StockAlertNotifier
{
    public static async Task<IReadOnlyList<(Guid UserId, NotificationPushDto Payload)>> PersistAlertAsync(
        StockAlert? alert,
        int locationFloor,
        DateTimeOffset now,
        INotificationRepository notifications,
        CancellationToken cancellationToken,
        NotificationDispatcher? dispatcher = null)
    {
        if (alert is null)
        {
            return [];
        }

        var (type, title, body) = alert.NewState switch
        {
            StockState.Low => (
                "stock.low",
                $"Low stock {alert.ItemCode}",
                $"{alert.ItemCode} at {alert.LocationCode} is low ({alert.Available:0.###} available, reorder {alert.ReorderLevel:0.###})."),
            StockState.Out => (
                "stock.out",
                $"Out of stock {alert.ItemCode}",
                $"{alert.ItemCode} at {alert.LocationCode} is out of stock ({alert.Available:0.###} available)."),
            _ => (
                "stock.recovered",
                $"Stock recovered {alert.ItemCode}",
                $"{alert.ItemCode} at {alert.LocationCode} recovered to {alert.Available:0.###} available."),
        };

        if (dispatcher is not null)
        {
            var dispatched = await dispatcher.EnqueueEventAsync(
                new NotificationDispatchRequest(
                    type,
                    new RecipientContext(LocationFloor: locationFloor),
                    new NotificationTemplateContext(
                        ItemCode: alert.ItemCode,
                        LocationName: alert.LocationCode,
                        Detail: body),
                    EntityType: "Item",
                    EntityId: alert.ItemId,
                    PersistInAppImmediately: true),
                cancellationToken);
            return dispatched.KeyedPushes;
        }

        var recipientIds = await notifications.GetAlertRecipientIdsAsync(locationFloor, cancellationToken);
        if (recipientIds.Count == 0)
        {
            return [];
        }

        var records = recipientIds
            .Distinct()
            .Select(userId => Notification.Create(
                userId,
                type,
                title,
                body,
                entityType: "Item",
                entityId: alert.ItemId,
                createdAt: now))
            .ToList();

        await notifications.AddRangeAsync(records, cancellationToken);
        return [];
    }
}

public sealed class ListStockBalancesHandler(
    ICurrentUser currentUser,
    IStockRepository stock)
{
    public async Task<Result<IReadOnlyList<StockBalanceDto>>> HandleAsync(
        ListStockBalancesQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockView))
        {
            return Result.Failure<IReadOnlyList<StockBalanceDto>>(StockErrors.Forbidden);
        }

        StockState? state = null;
        if (!string.IsNullOrWhiteSpace(query.State))
        {
            if (!Enum.TryParse<StockState>(query.State.Trim(), ignoreCase: true, out var parsed))
            {
                return Result.Failure<IReadOnlyList<StockBalanceDto>>(
                    ValidationErrors.For("state", $"Invalid stock state '{query.State}'."));
            }

            state = parsed;
        }

        var balances = await stock.ListBalancesAsync(
            string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim().ToUpperInvariant(),
            string.IsNullOrWhiteSpace(query.Item) ? null : query.Item.Trim(),
            state,
            cancellationToken);

        return Result.Success(balances);
    }
}

public sealed class StockInHandler(
    ICurrentUser currentUser,
    IStockRepository stock,
    INotificationRepository notifications,
    MaterialAllocator materialAllocator,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly StockInValidator Validator = new();

    public async Task<Result<StockBalanceDto>> HandleAsync(
        StockInCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockManageOwn))
        {
            return Result.Failure<StockBalanceDto>(StockErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<StockBalanceDto>(ValidationErrors.From(validation));
        }

        var item = await stock.FindItemByIdAsync(command.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<StockBalanceDto>(StockErrors.NotFound("Item was not found."));
        }

        var location = await stock.FindLocationByCodeAsync(command.LocationCode.Trim().ToUpperInvariant(), cancellationToken);
        if (location is null)
        {
            return Result.Failure<StockBalanceDto>(StockErrors.NotFound("Location was not found."));
        }

        var storeCheck = StockAccess.EnsureCanActOnStore(currentUser, location);
        if (!storeCheck.IsSuccess)
        {
            return Result.Failure<StockBalanceDto>(storeCheck.Error!);
        }

        var now = timeProvider.GetUtcNow();
        var movementDate = command.Date ?? DateOnly.FromDateTime(now.UtcDateTime);

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var itemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, location.Id, ct);
            var posted = StockLedger.Post(
                itemLocation,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: location.Code,
                    Type: StockMovementType.StockIn,
                    Quantity: command.Quantity,
                    At: now,
                    UnitCost: command.UnitCost,
                    Reference: command.Reference,
                    SupplierId: command.SupplierId,
                    ApprovedBy: currentUser.UserId,
                    MovementDate: movementDate));

            if (!posted.IsSuccess)
            {
                return Result.Failure<StockBalanceDto>(posted.Error!);
            }

            await stock.AddMovementAsync(posted.Value.Movement, ct);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, location.Floor, now, notifications, ct);
            await materialAllocator.AutoCompleteShortageOrdersAsync(item, location, itemLocation, currentUser.UserId ?? Guid.Empty, now, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var state = StockStateCalculator.Compute(itemLocation.Available, itemLocation.ReorderLevel);
            return Result.Success(new StockBalanceDto(
                item.Id,
                item.Code,
                item.NameEn,
                item.NameAm,
                item.Unit,
                location.Id,
                location.Code,
                location.NameEn,
                location.NameAm,
                itemLocation.OnHand,
                itemLocation.Reserved,
                itemLocation.Available,
                itemLocation.ReorderLevel,
                state.ToString()));
        }, cancellationToken);
    }
}

public sealed class ListStockMovementsHandler(
    ICurrentUser currentUser,
    IStockRepository stock)
{
    public async Task<Result<IReadOnlyList<StockMovementDto>>> HandleAsync(
        ListStockMovementsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockView))
        {
            return Result.Failure<IReadOnlyList<StockMovementDto>>(StockErrors.Forbidden);
        }

        var movements = await stock.ListMovementsAsync(
            query.ItemId,
            string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim().ToUpperInvariant(),
            query.From,
            query.To,
            cancellationToken);

        return Result.Success(movements);
    }
}

public sealed class CreateDamageRequestHandler(
    ICurrentUser currentUser,
    IStockRepository stock,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    private static readonly CreateDamageRequestValidator Validator = new();

    public async Task<Result<DamageRequestDto>> HandleAsync(
        CreateDamageRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockRequestDamage) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<DamageRequestDto>(StockErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<DamageRequestDto>(ValidationErrors.From(validation));
        }

        var item = await stock.FindItemByIdAsync(command.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<DamageRequestDto>(StockErrors.NotFound("Item was not found."));
        }

        var location = await stock.FindLocationByCodeAsync(command.LocationCode.Trim().ToUpperInvariant(), cancellationToken);
        if (location is null)
        {
            return Result.Failure<DamageRequestDto>(StockErrors.NotFound("Location was not found."));
        }

        var storeCheck = StockAccess.EnsureCanActOnStore(currentUser, location);
        if (!storeCheck.IsSuccess)
        {
            return Result.Failure<DamageRequestDto>(storeCheck.Error!);
        }

        var now = timeProvider.GetUtcNow();
        var created = DamageRequest.Create(
            item.Id,
            location.Id,
            command.Quantity,
            command.Reason,
            command.PhotoFileId,
            actorId,
            now);

        if (!created.IsSuccess)
        {
            return Result.Failure<DamageRequestDto>(created.Error!);
        }

        var pendingPushes = await unitOfWork.WithTransactionAsync(async ct =>
        {
            await stock.AddDamageRequestAsync(created.Value, ct);
            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> pushes = [];
            if (notificationDispatcher is not null)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.DamageRequestPending,
                        new RecipientContext(LocationFloor: location.Floor),
                        new NotificationTemplateContext(
                            ItemCode: item.Code,
                            LocationName: location.Code,
                            Detail: $"Damage request for {item.Code} at {location.Code} ({command.Quantity:0.###} {item.Unit}) is awaiting approval."),
                        EntityType: "DamageRequest",
                        EntityId: created.Value.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.DamageRequestPending}:{created.Value.Id}",
                        PersistInAppImmediately: true),
                    ct);
                pushes = dispatched.KeyedPushes;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return pushes;
        }, cancellationToken);

        await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], pendingPushes, cancellationToken);

        var userNames = await stock.GetUserNamesAsync([actorId], cancellationToken);
        return Result.Success(ToDto(created.Value, item, location, userNames));
    }

    internal static DamageRequestDto ToDto(
        DamageRequest req,
        Item item,
        Location location,
        IReadOnlyDictionary<Guid, string> userNames) => new(
            req.Id,
            req.ItemId,
            item.Code,
            item.NameEn,
            item.NameAm,
            req.LocationId,
            location.Code,
            req.Quantity,
            req.Reason,
            req.PhotoFileId,
            req.Status.ToString(),
            req.RequestedBy,
            userNames.GetValueOrDefault(req.RequestedBy),
            req.RequestedAt,
            req.DecidedBy,
            req.DecidedBy is { } decidedBy ? userNames.GetValueOrDefault(decidedBy) : null,
            req.DecidedAt,
            req.DecisionNote,
            req.MovementId);
}

public sealed class DecideDamageRequestHandler(
    ICurrentUser currentUser,
    IStockRepository stock,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    private static readonly DecideDamageRequestValidator Validator = new();

    public async Task<Result<DamageRequestDto>> HandleAsync(
        DecideDamageRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockApproveDamage) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<DamageRequestDto>(StockErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<DamageRequestDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();
        var isApprove = string.Equals(command.Decision.Trim(), "approve", StringComparison.OrdinalIgnoreCase);

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var req = await stock.FindDamageRequestByIdAsync(command.Id, ct);
            if (req is null)
            {
                return Result.Failure<DamageRequestDto>(StockErrors.NotFound("Damage request was not found."));
            }

            var item = await stock.FindItemByIdAsync(req.ItemId, ct);
            if (item is null)
            {
                return Result.Failure<DamageRequestDto>(StockErrors.NotFound("Item was not found."));
            }

            var location = await stock.FindLocationByIdAsync(req.LocationId, ct);
            if (location is null)
            {
                return Result.Failure<DamageRequestDto>(StockErrors.NotFound("Location was not found."));
            }

            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> alertPushes = [];
            if (isApprove)
            {
                var itemLocation = await stock.LockOrCreateItemLocationAsync(req.ItemId, req.LocationId, ct);
                var approved = req.Approve(itemLocation, item.Code, location.Code, actorId, now, command.Note);
                if (!approved.IsSuccess)
                {
                    return Result.Failure<DamageRequestDto>(approved.Error!);
                }

                await stock.AddMovementAsync(approved.Value.Movement, ct);
                alertPushes = await StockAlertNotifier.PersistAlertAsync(
                    approved.Value.Alert,
                    location.Floor,
                    now,
                    notifications,
                    ct,
                    notificationDispatcher);
            }
            else
            {
                var rejected = req.Reject(actorId, now, command.Note);
                if (!rejected.IsSuccess)
                {
                    return Result.Failure<DamageRequestDto>(rejected.Error!);
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], alertPushes, ct);

            var ids = req.DecidedBy is { } d ? new[] { req.RequestedBy, d } : [req.RequestedBy];
            var userNames = await stock.GetUserNamesAsync(ids, ct);
            return Result.Success(CreateDamageRequestHandler.ToDto(req, item, location, userNames));
        }, cancellationToken);
    }
}

public sealed class ListDamageRequestsHandler(
    ICurrentUser currentUser,
    IStockRepository stock)
{
    public async Task<Result<IReadOnlyList<DamageRequestDto>>> HandleAsync(
        ListDamageRequestsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockView))
        {
            return Result.Failure<IReadOnlyList<DamageRequestDto>>(StockErrors.Forbidden);
        }

        DamageRequestStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<DamageRequestStatus>(query.Status.Trim(), ignoreCase: true, out var parsed))
            {
                return Result.Failure<IReadOnlyList<DamageRequestDto>>(
                    ValidationErrors.For("status", $"Invalid damage request status '{query.Status}'."));
            }

            status = parsed;
        }

        var items = await stock.ListDamageRequestsAsync(
            status,
            string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim().ToUpperInvariant(),
            cancellationToken);

        return Result.Success(items);
    }
}

public sealed class CreateTransferHandler(
    ICurrentUser currentUser,
    IStockRepository stock,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly CreateTransferValidator Validator = new();

    public async Task<Result<StockTransferDto>> HandleAsync(
        CreateTransferCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockManageOwn) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<StockTransferDto>(StockErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<StockTransferDto>(ValidationErrors.From(validation));
        }

        var item = await stock.FindItemByIdAsync(command.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<StockTransferDto>(StockErrors.NotFound("Item was not found."));
        }

        var fromLocation = await stock.FindLocationByCodeAsync(command.From.Trim().ToUpperInvariant(), cancellationToken);
        var toLocation = await stock.FindLocationByCodeAsync(command.To.Trim().ToUpperInvariant(), cancellationToken);
        if (fromLocation is null || toLocation is null)
        {
            return Result.Failure<StockTransferDto>(StockErrors.NotFound("Location was not found."));
        }

        var storeCheck = StockAccess.EnsureCanActOnStore(currentUser, fromLocation);
        if (!storeCheck.IsSuccess)
        {
            return Result.Failure<StockTransferDto>(storeCheck.Error!);
        }

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var fromItemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, fromLocation.Id, ct);
            var posted = StockLedger.Post(
                fromItemLocation,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: fromLocation.Code,
                    Type: StockMovementType.TransferOut,
                    Quantity: command.Quantity,
                    At: now,
                    Reference: $"TRF-OUT-{toLocation.Code}",
                    ApprovedBy: actorId,
                    MovementDate: today));

            if (!posted.IsSuccess)
            {
                return Result.Failure<StockTransferDto>(posted.Error!);
            }

            var transfer = StockTransfer.Create(
                item.Id,
                fromLocation.Id,
                toLocation.Id,
                command.Quantity,
                posted.Value.Movement.Id,
                actorId,
                now);

            if (!transfer.IsSuccess)
            {
                return Result.Failure<StockTransferDto>(transfer.Error!);
            }

            await stock.AddMovementAsync(posted.Value.Movement, ct);
            await stock.AddTransferAsync(transfer.Value, ct);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, fromLocation.Floor, now, notifications, ct);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(ToDto(transfer.Value, item, fromLocation, toLocation));
        }, cancellationToken);
    }

    internal static StockTransferDto ToDto(
        StockTransfer t,
        Item item,
        Location fromLocation,
        Location toLocation) => new(
            t.Id,
            t.ItemId,
            item.Code,
            item.NameEn,
            item.NameAm,
            t.FromLocationId,
            fromLocation.Code,
            t.ToLocationId,
            toLocation.Code,
            t.Quantity,
            t.Status.ToString(),
            t.OutMovementId,
            t.InMovementId,
            t.CreatedBy,
            t.CreatedAt,
            t.ReceivedBy,
            t.ReceivedAt);
}

public sealed class ReceiveTransferHandler(
    ICurrentUser currentUser,
    IStockRepository stock,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<StockTransferDto>> HandleAsync(
        ReceiveTransferCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockManageOwn) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<StockTransferDto>(StockErrors.Forbidden);
        }

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var transfer = await stock.FindTransferByIdAsync(command.Id, ct);
            if (transfer is null)
            {
                return Result.Failure<StockTransferDto>(StockErrors.NotFound("Stock transfer was not found."));
            }

            var item = await stock.FindItemByIdAsync(transfer.ItemId, ct);
            var fromLocation = await stock.FindLocationByIdAsync(transfer.FromLocationId, ct);
            var toLocation = await stock.FindLocationByIdAsync(transfer.ToLocationId, ct);
            if (item is null || fromLocation is null || toLocation is null)
            {
                return Result.Failure<StockTransferDto>(StockErrors.NotFound("Transfer reference was not found."));
            }

            var storeCheck = StockAccess.EnsureCanActOnStore(currentUser, toLocation);
            if (!storeCheck.IsSuccess)
            {
                return Result.Failure<StockTransferDto>(storeCheck.Error!);
            }

            if (transfer.Status != StockTransferStatus.InTransit)
            {
                return Result.Failure<StockTransferDto>(
                    new DomainError("STOCK_TRANSFER_NOT_PENDING", "Stock transfer has already been received."));
            }

            var toItemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, toLocation.Id, ct);
            var posted = StockLedger.Post(
                toItemLocation,
                new StockPostRequest(
                    ItemCode: item.Code,
                    LocationCode: toLocation.Code,
                    Type: StockMovementType.TransferIn,
                    Quantity: transfer.Quantity,
                    At: now,
                    Reference: $"TRF-IN-{fromLocation.Code}",
                    ApprovedBy: actorId,
                    MovementDate: today));

            if (!posted.IsSuccess)
            {
                return Result.Failure<StockTransferDto>(posted.Error!);
            }

            var received = transfer.MarkReceived(posted.Value.Movement.Id, actorId, now);
            if (!received.IsSuccess)
            {
                return Result.Failure<StockTransferDto>(received.Error!);
            }

            await stock.AddMovementAsync(posted.Value.Movement, ct);
            await StockAlertNotifier.PersistAlertAsync(posted.Value.Alert, toLocation.Floor, now, notifications, ct);
            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(CreateTransferHandler.ToDto(transfer, item, fromLocation, toLocation));
        }, cancellationToken);
    }
}

public sealed class ListTransfersHandler(
    ICurrentUser currentUser,
    IStockRepository stock)
{
    public async Task<Result<IReadOnlyList<StockTransferDto>>> HandleAsync(
        ListTransfersQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockView))
        {
            return Result.Failure<IReadOnlyList<StockTransferDto>>(StockErrors.Forbidden);
        }

        StockTransferStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<StockTransferStatus>(query.Status.Trim(), ignoreCase: true, out var parsed))
            {
                return Result.Failure<IReadOnlyList<StockTransferDto>>(
                    ValidationErrors.For("status", $"Invalid transfer status '{query.Status}'."));
            }

            status = parsed;
        }

        var items = await stock.ListTransfersAsync(
            status,
            string.IsNullOrWhiteSpace(query.Location) ? null : query.Location.Trim().ToUpperInvariant(),
            cancellationToken);

        return Result.Success(items);
    }
}

public sealed class SubmitStockCountHandler(
    ICurrentUser currentUser,
    IStockRepository stock,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly SubmitStockCountValidator Validator = new();

    public async Task<Result<StockCountDto>> HandleAsync(
        SubmitStockCountCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockCount) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<StockCountDto>(StockErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<StockCountDto>(ValidationErrors.From(validation));
        }

        var location = await stock.FindLocationByCodeAsync(command.LocationCode.Trim().ToUpperInvariant(), cancellationToken);
        if (location is null)
        {
            return Result.Failure<StockCountDto>(StockErrors.NotFound("Location was not found."));
        }

        var storeCheck = StockAccess.EnsureCanActOnStore(currentUser, location);
        if (!storeCheck.IsSuccess)
        {
            return Result.Failure<StockCountDto>(storeCheck.Error!);
        }

        // Lock rows in ascending ItemId order to prevent deadlocks on concurrent counts.
        var sortedLines = command.Lines
            .OrderBy(l => l.ItemId)
            .ToList();

        var itemIds = sortedLines.Select(l => l.ItemId).Distinct().ToList();
        var itemsMap = await stock.GetItemsByIdsAsync(itemIds, cancellationToken);
        foreach (var id in itemIds)
        {
            if (!itemsMap.ContainsKey(id))
            {
                return Result.Failure<StockCountDto>(StockErrors.NotFound($"Item '{id}' was not found."));
            }
        }

        var now = timeProvider.GetUtcNow();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var count = StockCount.Create(location.Id, actorId, now);
            var alerts = new List<StockAlert>();
            var movements = new List<StockMovement>();

            foreach (var line in sortedLines)
            {
                var item = itemsMap[line.ItemId];
                var itemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, location.Id, ct);
                var lineResult = count.AddLine(itemLocation, item.Code, location.Code, line.CountedQty, line.Reason);
                if (!lineResult.IsSuccess)
                {
                    return Result.Failure<StockCountDto>(lineResult.Error!);
                }

                if (lineResult.Value is { } posted)
                {
                    movements.Add(posted.Movement);
                    if (posted.Alert is { } alert)
                    {
                        alerts.Add(alert);
                    }
                }
            }

            foreach (var movement in movements)
            {
                await stock.AddMovementAsync(movement, ct);
            }

            await stock.AddCountAsync(count, ct);

            foreach (var alert in alerts)
            {
                await StockAlertNotifier.PersistAlertAsync(alert, location.Floor, now, notifications, ct);
            }

            await unitOfWork.SaveChangesAsync(ct);

            return Result.Success(ToDto(count, location, itemsMap));
        }, cancellationToken);
    }

    internal static StockCountDto ToDto(
        StockCount count,
        Location location,
        IReadOnlyDictionary<Guid, Item> itemsMap) => new(
            count.Id,
            count.LocationId,
            location.Code,
            count.CountedBy,
            count.At,
            count.Lines.Select(line =>
            {
                var item = itemsMap.GetValueOrDefault(line.ItemId);
                return new StockCountLineDto(
                    line.Id,
                    line.ItemId,
                    item?.Code ?? string.Empty,
                    item?.NameEn ?? string.Empty,
                    item?.NameAm ?? string.Empty,
                    line.SystemQty,
                    line.CountedQty,
                    line.Variance,
                    line.Reason,
                    line.AdjustmentMovementId);
            }).ToList());
}

public sealed class GetStockCountHandler(
    ICurrentUser currentUser,
    IStockRepository stock)
{
    public async Task<Result<StockCountDto>> HandleAsync(
        GetStockCountQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.StockCount))
        {
            return Result.Failure<StockCountDto>(StockErrors.Forbidden);
        }

        var count = await stock.FindCountByIdAsync(query.Id, cancellationToken);
        if (count is null)
        {
            return Result.Failure<StockCountDto>(StockErrors.NotFound("Stock count was not found."));
        }

        var location = await stock.FindLocationByIdAsync(count.LocationId, cancellationToken);
        if (location is null)
        {
            return Result.Failure<StockCountDto>(StockErrors.NotFound("Location was not found."));
        }

        var itemIds = count.Lines.Select(l => l.ItemId).Distinct().ToList();
        var itemsMap = await stock.GetItemsByIdsAsync(itemIds, cancellationToken);

        return Result.Success(SubmitStockCountHandler.ToDto(count, location, itemsMap));
    }
}
