using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Files;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Orders;
using Taza.Application.Files;
using Taza.Domain.Common;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Features.Tickets;

internal static class TicketErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to access this production ticket.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "Production ticket was not found.");

    public static DomainError ConcurrencyConflict { get; } =
        new("CONCURRENCY_CONFLICT", "The production ticket was modified by another user. Reload and try again.");
}

internal static class TicketHandlerSupport
{
    public static int? ResolveFloorFilter(Role? role, int? requestedFloor) => role switch
    {
        Role.PrintLead or Role.PrintOperator => 2,
        Role.GarmentLead or Role.GarmentOperator => 6,
        Role.SecondManager => requestedFloor is 2 or 6 ? requestedFloor : null,
        _ => null,
    };

    public static bool CanViewFloor(Role? role, int ticketFloor) => role switch
    {
        Role.SecondManager => true,
        Role.PrintLead or Role.PrintOperator => ticketFloor == 2,
        Role.GarmentLead or Role.GarmentOperator => ticketFloor == 6,
        _ => false,
    };

    public static bool IsValidAssigneeForFloor(UserRecord user, int floor) => floor switch
    {
        2 => user.Role is Role.PrintOperator or Role.PrintLead,
        6 => user.Role is Role.GarmentOperator or Role.GarmentLead,
        _ => false,
    };

    public static async Task<TicketDto> BuildDtoAsync(
        ProductionTicket ticket,
        Order order,
        IOrderRepository orders,
        IFileRepository files,
        IMaterialRepository materials,
        CancellationToken cancellationToken,
        ITicketRepository? tickets = null)
    {
        var clientName = await orders.GetClientNameAsync(order.ClientId, cancellationToken) ?? string.Empty;
        var userNames = ticket.AssignedUserIds.Count > 0
            ? await orders.GetUserNamesAsync(ticket.AssignedUserIds, cancellationToken)
            : new Dictionary<Guid, string>();

        var approvedProofFileIds = order.Proofs
            .Where(p => p.IsApproved)
            .SelectMany(p => p.FileIds);
        var fileIds = approvedProofFileIds
            .Concat(ticket.PhotoFileIds)
            .Distinct()
            .ToArray();

        IReadOnlyDictionary<Guid, StoredFileSummaryDto>? filesById = null;
        if (fileIds.Length > 0)
        {
            var stored = await files.FindByIdsAsync(fileIds, cancellationToken);
            filesById = stored.ToDictionary(
                f => f.Id,
                f => new StoredFileSummaryDto(
                    f.Id,
                    f.OriginalName,
                    f.MimeType,
                    f.SizeBytes,
                    f.ThumbnailObjectKey is not null));
        }

        var orderMaterials = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var outputs = tickets is null
            ? []
            : await tickets.GetOutputsByTicketIdsAsync([ticket.Id], cancellationToken);
        var line = order.Lines.FirstOrDefault(l => l.Id == ticket.OrderLineId) ?? order.Lines[0];

        return TicketDtoMapper.ToDto(ticket, order, line, clientName, userNames, filesById, orderMaterials, outputs);
    }

    public static bool AreAllLatestSampleTicketsReady(Order order, IReadOnlyList<ProductionTicket> orderTickets)
    {
        var productionLineIds = order.Lines
            .Where(l => l.Kind is OrderLineKind.Print or OrderLineKind.Garment)
            .Select(l => l.Id)
            .ToList();

        if (productionLineIds.Count == 0)
        {
            return false;
        }

        var sampleTickets = orderTickets
            .Where(t => t.Type == ProductionTicketType.Sample)
            .ToList();

        foreach (var lineId in productionLineIds)
        {
            var latestForLine = sampleTickets
                .Where(t => t.OrderLineId == lineId)
                .OrderByDescending(t => t.Revision)
                .ThenByDescending(t => t.CreatedAt)
                .FirstOrDefault();

            if (latestForLine is null || latestForLine.Status != ProductionTicketStatus.Ready)
            {
                return false;
            }
        }

        return true;
    }
}

public sealed class ListTicketsHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials)
{
    public async Task<Result<IReadOnlyList<TicketDto>>> HandleAsync(
        ListTicketsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsViewOwn)
            || currentUser.Role is not { } role)
        {
            return Result.Failure<IReadOnlyList<TicketDto>>(TicketErrors.Forbidden);
        }

        var floorFilter = TicketHandlerSupport.ResolveFloorFilter(role, query.Floor);
        if (role != Role.SecondManager && floorFilter is null)
        {
            return Result.Failure<IReadOnlyList<TicketDto>>(TicketErrors.Forbidden);
        }

        var rows = await tickets.ListAsync(floorFilter, query.Status, cancellationToken);
        if (rows.Count == 0)
        {
            return Result.Success<IReadOnlyList<TicketDto>>([]);
        }

        var orderCache = new Dictionary<Guid, Order>();
        var dtos = new List<TicketDto>(rows.Count);
        foreach (var ticket in rows)
        {
            if (!orderCache.TryGetValue(ticket.OrderId, out var order))
            {
                order = await orders.FindByIdAsync(ticket.OrderId, cancellationToken);
                if (order is null)
                {
                    continue;
                }

                orderCache[ticket.OrderId] = order;
            }

            dtos.Add(await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, cancellationToken, tickets));
        }

        return Result.Success<IReadOnlyList<TicketDto>>(dtos);
    }
}

public sealed class ListTicketOperatorsHandler(
    ICurrentUser currentUser,
    IUserRepository users)
{
    public async Task<Result<IReadOnlyList<TicketUserDto>>> HandleAsync(
        ListTicketOperatorsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsAssign)
            || currentUser.Role is not { } role)
        {
            return Result.Failure<IReadOnlyList<TicketUserDto>>(TicketErrors.Forbidden);
        }

        var floorFilter = TicketHandlerSupport.ResolveFloorFilter(role, query.Floor);
        if (role != Role.SecondManager && floorFilter is null)
        {
            return Result.Failure<IReadOnlyList<TicketUserDto>>(TicketErrors.Forbidden);
        }

        var result = new List<TicketUserDto>();
        if (floorFilter is null or 2)
        {
            var (printOps, _) = await users.ListAsync(
                new UserListFilter(null, Role.PrintOperator, true, 1, 100),
                cancellationToken);
            result.AddRange(printOps.Select(u => new TicketUserDto(u.Id, u.Name)));
        }

        if (floorFilter is null or 6)
        {
            var (garmentOps, _) = await users.ListAsync(
                new UserListFilter(null, Role.GarmentOperator, true, 1, 100),
                cancellationToken);
            result.AddRange(garmentOps.Select(u => new TicketUserDto(u.Id, u.Name)));
        }

        return Result.Success<IReadOnlyList<TicketUserDto>>(result);
    }
}

public sealed class GetTicketHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials)
{
    public async Task<Result<TicketDto>> HandleAsync(
        GetTicketQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsViewOwn)
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        var ticket = await tickets.GetByIdAsync(query.Id, cancellationToken);
        if (ticket is null)
        {
            return Result.Failure<TicketDto>(TicketErrors.NotFound);
        }

        if (!TicketHandlerSupport.CanViewFloor(role, ticket.Floor))
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(ticket.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<TicketDto>(OrderErrors.NotFound);
        }

        var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, cancellationToken, tickets);
        return Result.Success(dto);
    }
}

public sealed class AssignTicketHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IUserRepository users,
    IFileRepository files,
    IMaterialRepository materials,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<TicketDto>> HandleAsync(
        AssignTicketCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsAssign)
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var ticket = await tickets.GetByIdAsync(command.Id, ct);
            if (ticket is null)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            if (!TicketHandlerSupport.CanViewFloor(role, ticket.Floor))
            {
                return Result.Failure<TicketDto>(TicketErrors.Forbidden);
            }

            if (command.RowVersion is { } expectedVersion && ticket.RowVersion != expectedVersion)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var requestedIds = command.UserIds?
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList() ?? [];

            foreach (var userId in requestedIds)
            {
                var user = await users.FindByIdAsync(userId, ct);
                if (user is null || !user.IsActive)
                {
                    return Result.Failure<TicketDto>(new DomainError(
                        "USER_NOT_FOUND",
                        "One or more assigned users were not found or are inactive."));
                }

                if (!TicketHandlerSupport.IsValidAssigneeForFloor(user, ticket.Floor))
                {
                    return Result.Failure<TicketDto>(new DomainError(
                        "AUTH_FORBIDDEN",
                        $"User '{user.UserName}' cannot be assigned to a floor {ticket.Floor} ticket."));
                }
            }

            var assigned = ticket.Assign(requestedIds, timeProvider.GetUtcNow());
            if (!assigned.IsSuccess)
            {
                return Result.Failure<TicketDto>(assigned.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var order = await orders.FindByIdAsync(ticket.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<TicketDto>(OrderErrors.NotFound);
            }

            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> assignedPushes = [];
            if (notificationDispatcher is not null && requestedIds.Count > 0)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.TicketAssigned,
                        new RecipientContext(
                            OrderFloor: ticket.Floor,
                            AssignedWorkerIds: requestedIds),
                        new NotificationTemplateContext(
                            OrderId: order.Id,
                            OrderNo: order.OrderNo),
                        EntityType: "ticket",
                        EntityId: ticket.Id,
                        PersistInAppImmediately: true),
                    ct);
                assignedPushes = dispatched.KeyedPushes;
                await unitOfWork.SaveChangesAsync(ct);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], assignedPushes, ct);

            var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ChangeTicketStatusHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<TicketDto>> HandleAsync(
        ChangeTicketStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsUpdateOwn)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        if (command.Status is not { } newStatus)
        {
            return Result.Failure<TicketDto>(ValidationErrors.For("status", "Status is required."));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var ticket = await tickets.GetByIdAsync(command.Id, ct);
            if (ticket is null)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            var canWork = ticket.EnsureCanWork(role, actorId, currentUser.Floor);
            if (!canWork.IsSuccess)
            {
                return Result.Failure<TicketDto>(canWork.Error!);
            }

            if (command.RowVersion is { } expectedVersion && ticket.RowVersion != expectedVersion)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var changed = ticket.ChangeStatus(newStatus, command.PauseReason, timeProvider.GetUtcNow());
            if (!changed.IsSuccess)
            {
                return Result.Failure<TicketDto>(changed.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var order = await orders.FindByIdAsync(ticket.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<TicketDto>(OrderErrors.NotFound);
            }

            var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class AddTicketPhotosHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<TicketDto>> HandleAsync(
        AddTicketPhotosCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsUpdateOwn)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        if (command.FileIds is null || command.FileIds.Count == 0)
        {
            return Result.Failure<TicketDto>(ValidationErrors.For("fileIds", "At least one photo file id is required."));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var ticket = await tickets.GetByIdAsync(command.Id, ct);
            if (ticket is null)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            var canWork = ticket.EnsureCanWork(role, actorId, currentUser.Floor);
            if (!canWork.IsSuccess)
            {
                return Result.Failure<TicketDto>(canWork.Error!);
            }

            if (command.RowVersion is { } expectedVersion && ticket.RowVersion != expectedVersion)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var attach = await OrderHandlerSupport.AttachOrderFilesAsync(
                ticket.OrderId,
                command.FileIds,
                files,
                "fileIds",
                ct);
            if (!attach.IsSuccess)
            {
                return Result.Failure<TicketDto>(attach.Error!);
            }

            var added = ticket.AddPhotos(command.FileIds, timeProvider.GetUtcNow());
            if (!added.IsSuccess)
            {
                return Result.Failure<TicketDto>(added.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var order = await orders.FindByIdAsync(ticket.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<TicketDto>(OrderErrors.NotFound);
            }

            var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class MarkSampleReadyHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials,
    MaterialAllocator materialAllocator,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<TicketDto>> HandleAsync(
        MarkSampleReadyCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsUpdateOwn)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var ticket = await tickets.GetByIdAsync(command.Id, ct);
            if (ticket is null)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            var canWork = ticket.EnsureCanWork(role, actorId, currentUser.Floor);
            if (!canWork.IsSuccess)
            {
                return Result.Failure<TicketDto>(canWork.Error!);
            }

            if (command.RowVersion is { } expectedVersion && ticket.RowVersion != expectedVersion)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var order = await orders.FindByIdAsync(ticket.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<TicketDto>(OrderErrors.NotFound);
            }

            var now = timeProvider.GetUtcNow();
            if (command.PhotoFileIds is { Count: > 0 })
            {
                var attach = await OrderHandlerSupport.AttachOrderFilesAsync(
                    order.Id,
                    command.PhotoFileIds,
                    files,
                    "photoFileIds",
                    ct);
                if (!attach.IsSuccess)
                {
                    return Result.Failure<TicketDto>(attach.Error!);
                }

                var addPhotos = ticket.AddPhotos(command.PhotoFileIds, now);
                if (!addPhotos.IsSuccess)
                {
                    return Result.Failure<TicketDto>(addPhotos.Error!);
                }
            }

            var markedReady = ticket.MarkReady(now);
            if (!markedReady.IsSuccess)
            {
                return Result.Failure<TicketDto>(markedReady.Error!);
            }

            var lineIssue = await materialAllocator.IssueSampleMaterialsAsync(
                order,
                ticket.OrderLineId,
                actorId,
                now,
                ct);
            if (!lineIssue.IsSuccess)
            {
                return Result.Failure<TicketDto>(lineIssue.Error!);
            }

            var orderTickets = await tickets.GetByOrderIdAsync(order.Id, ct);
            var allReady = TicketHandlerSupport.AreAllLatestSampleTicketsReady(order, orderTickets);

            var applied = order.Apply(
                "mark-sample-ready",
                new OrderActionContext(
                    role,
                    actorId,
                    now,
                    TicketFloor: ticket.Floor,
                    TicketHasPhoto: ticket.PhotoFileIds.Count >= 1,
                    IsTicketAssignedToActor: role == Role.SecondManager
                        || role is Role.PrintLead or Role.GarmentLead
                        || ticket.AssignedUserIds.Contains(actorId),
                    AllSampleTicketsReady: allReady));
            if (!applied.IsSuccess)
            {
                return Result.Failure<TicketDto>(applied.Error!);
            }

            if (order.Status == OrderStatus.SampleReady)
            {
                var wholeOrderIssue = await materialAllocator.IssueSampleMaterialsAsync(
                    order,
                    orderLineId: null,
                    actorId,
                    now,
                    ct);
                if (!wholeOrderIssue.IsSuccess)
                {
                    return Result.Failure<TicketDto>(wholeOrderIssue.Error!);
                }

                IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> samplePushes = [];
                if (notificationDispatcher is not null)
                {
                    var dispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.SampleReady,
                            new RecipientContext(),
                            new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                            EntityType: "order",
                            EntityId: order.Id,
                            PersistInAppImmediately: true),
                        ct);
                    samplePushes = dispatched.KeyedPushes;
                }
                else
                {
                    var managerIds = await notifications.GetManagerRecipientIdsAsync(ct);
                    if (managerIds.Count > 0)
                    {
                        var records = managerIds
                            .Distinct()
                            .Select(userId => Notification.Create(
                                userId,
                                "sample_ready",
                                "Sample ready",
                                $"Sample is ready for review on {order.OrderNo}.",
                                entityType: "order",
                                entityId: order.Id,
                                createdAt: now))
                            .ToList();
                        await notifications.AddRangeAsync(records, ct);
                    }
                }

                try
                {
                    await unitOfWork.SaveChangesAsync(ct);
                }
                catch (ConcurrencyConflictException)
                {
                    return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
                }

                await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], samplePushes, ct);

                var readyDto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
                return Result.Success(readyDto);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class LogProductionOutputHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<TicketDto>> HandleAsync(
        LogProductionOutputCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsReportOutput)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var ticket = await tickets.GetByIdAsync(command.Id, ct);
            if (ticket is null)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            var canWork = ticket.EnsureCanWork(role, actorId, currentUser.Floor);
            if (!canWork.IsSuccess)
            {
                return Result.Failure<TicketDto>(canWork.Error!);
            }

            if (ticket.Type != ProductionTicketType.Mass || ticket.Status == ProductionTicketStatus.Completed)
            {
                return Result.Failure<TicketDto>(new DomainError(
                    "ORDER_INVALID_TRANSITION",
                    "Outputs can only be logged on an active mass production ticket."));
            }

            var order = await orders.FindByIdAsync(ticket.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<TicketDto>(OrderErrors.NotFound);
            }

            var now = timeProvider.GetUtcNow();
            var date = command.Date ?? DateOnly.FromDateTime(now.UtcDateTime);
            var created = ProductionOutput.Create(
                ticket.Id,
                date,
                command.GoodQty,
                command.WasteQty,
                actorId,
                now,
                command.Size,
                command.Notes);
            if (!created.IsSuccess)
            {
                return Result.Failure<TicketDto>(created.Error!);
            }

            await tickets.AddOutputAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ReportProductionCompleteHandler(
    ICurrentUser currentUser,
    ITicketRepository tickets,
    IOrderRepository orders,
    IFileRepository files,
    IMaterialRepository materials,
    MaterialAllocator materialAllocator,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null,
    IBillingRepository? billing = null)
{
    public async Task<Result<TicketDto>> HandleAsync(
        ReportProductionCompleteCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.TicketsComplete)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<TicketDto>(TicketErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var ticket = await tickets.GetByIdAsync(command.TicketId, ct);
            if (ticket is null)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            if (command.OrderId is { } expectedOrderId && ticket.OrderId != expectedOrderId)
            {
                return Result.Failure<TicketDto>(TicketErrors.NotFound);
            }

            // Lock parent order row BEFORE reading sibling mass tickets so concurrent
            // completions of the last two tickets emit exactly one ProductionCompletedEvent.
            var order = await orders.LockByIdAsync(ticket.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<TicketDto>(OrderErrors.NotFound);
            }

            var canComplete = ticket.EnsureCanComplete(role, currentUser.Floor);
            if (!canComplete.IsSuccess)
            {
                return Result.Failure<TicketDto>(canComplete.Error!);
            }

            if (command.RowVersion is { } expectedVersion && ticket.RowVersion != expectedVersion)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            var now = timeProvider.GetUtcNow();
            var existingOutputs = await tickets.GetOutputsByTicketIdsAsync([ticket.Id], ct);
            var goodQty = existingOutputs.Sum(o => o.GoodQty);

            var orderTickets = await tickets.GetByOrderIdAsync(order.Id, ct);
            var massTickets = orderTickets
                .Where(t => t.Type == ProductionTicketType.Mass)
                .ToList();
            var allMassTicketsCompleted = massTickets.Count == 0
                || massTickets.All(t => t.Id == ticket.Id || t.Status == ProductionTicketStatus.Completed);

            var completed = ticket.MarkComplete(now);
            if (!completed.IsSuccess)
            {
                return Result.Failure<TicketDto>(completed.Error!);
            }

            var applied = order.Apply(
                "report-production-complete",
                new OrderActionContext(
                    role,
                    actorId,
                    now,
                    Reason: command.Reason,
                    TicketFloor: ticket.Floor,
                    TicketGoodQty: goodQty,
                    TicketTargetQty: ticket.TargetQty,
                    AllMassTicketsCompleted: allMassTicketsCompleted));
            if (!applied.IsSuccess)
            {
                return Result.Failure<TicketDto>(applied.Error!);
            }

            var adjusted = await materialAllocator.PostCompletionAdjustmentsAsync(
                order,
                command.ExtraIssued ?? [],
                command.Returned ?? [],
                actorId,
                now,
                ct);
            if (!adjusted.IsSuccess)
            {
                return Result.Failure<TicketDto>(adjusted.Error!);
            }

            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> completedPushes = [];
            var readyPushes = new List<(Guid UserId, NotificationPushDto Payload)>();
            if (applied.Value.OfType<ProductionCompletedEvent>().Any())
            {
                if (notificationDispatcher is not null)
                {
                    var dispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.ProductionCompleted,
                            new RecipientContext(),
                            new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                            EntityType: "order",
                            EntityId: order.Id,
                            PersistInAppImmediately: true),
                        ct);
                    completedPushes = dispatched.KeyedPushes;
                }
                else
                {
                    var recipientIds = await notifications.GetProductionCompletedRecipientIdsAsync(ct);
                    if (recipientIds.Count > 0)
                    {
                        var records = recipientIds
                            .Distinct()
                            .Select(userId => Notification.Create(
                                userId,
                                "production_completed",
                                "Production completed",
                                $"Production completed for {order.OrderNo}.",
                                entityType: "order",
                                entityId: order.Id,
                                createdAt: now))
                            .ToList();
                        await notifications.AddRangeAsync(records, ct);
                    }
                }

                if (billing is not null)
                {
                    await BillingSupport.RecalculateAndApplyReadyForDeliveryAsync(
                        order,
                        billing,
                        role,
                        actorId,
                        now,
                        timeProvider.GetAddisAbabaToday(),
                        ct,
                        notificationDispatcher,
                        readyPushes);
                }
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<TicketDto>(TicketErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], completedPushes, ct);
            if (readyPushes.Count > 0)
            {
                await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], readyPushes, ct);
            }

            var dto = await TicketHandlerSupport.BuildDtoAsync(ticket, order, orders, files, materials, ct, tickets);
            return Result.Success(dto);
        }, cancellationToken);
    }
}
