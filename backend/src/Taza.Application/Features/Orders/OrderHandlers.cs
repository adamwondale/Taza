using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Models;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Files;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Stock;
using Taza.Application.Features.Tickets;
using Taza.Application.Files;
using Taza.Domain.Billing;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Orders;

internal static class OrderErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to perform this order action.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "Order was not found.");

    public static DomainError ClientNotFound { get; } =
        new(
            "NOT_FOUND",
            "Client was not found.",
            new Dictionary<string, string[]> { ["clientId"] = ["Client was not found."] });

    public static DomainError ConcurrencyConflict { get; } =
        new("CONCURRENCY_CONFLICT", "The order was modified by another user. Reload and try again.");
}

internal static class OrderHandlerSupport
{
    public static IReadOnlyList<OrderLineInput> ToDomainLines(IReadOnlyList<OrderLineInputDto> lines) =>
        lines
            .Select(l => new OrderLineInput(
                l.Kind,
                l.Description,
                l.Quantity,
                l.Unit,
                l.UnitPrice,
                l.SizeBreakdown))
            .ToList();

    public static async Task<Result> AttachOrderFilesAsync(
        Guid orderId,
        IReadOnlyList<Guid>? fileIds,
        IFileRepository files,
        string fieldName,
        CancellationToken cancellationToken)
    {
        if (fileIds is null || fileIds.Count == 0)
        {
            return Result.Success();
        }

        if (fileIds.Any(id => id == Guid.Empty))
        {
            return Result.Failure(ValidationErrors.For(fieldName, "File id cannot be empty."));
        }

        var distinctIds = fileIds.Distinct().ToArray();
        var found = await files.FindByIdsAsync(distinctIds, cancellationToken);
        if (found.Count != distinctIds.Length)
        {
            return Result.Failure(ValidationErrors.For(fieldName, "One or more referenced files were not found."));
        }

        if (found.Any(f => f.OrderId is not null && f.OrderId != orderId))
        {
            return Result.Failure(ValidationErrors.For(fieldName, "One or more referenced files already belong to another order."));
        }

        foreach (var file in found)
        {
            file.AttachToOrder(orderId);
        }

        return Result.Success();
    }

    public static async Task<OrderDetailDto> BuildDetailDtoAsync(
        Order order,
        IOrderRepository orders,
        IFileRepository files,
        ICurrentUser currentUser,
        IDepositPolicy depositPolicy,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        ITicketRepository? tickets = null,
        IBillingRepository? billing = null,
        IOrderLinkRepository? orderLinks = null)
    {
        var clientName = await orders.GetClientNameAsync(order.ClientId, cancellationToken) ?? string.Empty;

        var orderTickets = tickets is not null
            ? await tickets.GetByOrderIdAsync(order.Id, cancellationToken)
            : [];

        var userIds = order.History.Select(h => h.UserId)
            .Concat(order.Proofs.Select(p => p.UploadedBy))
            .Concat(order.ApprovalLogs.Select(a => a.UserId))
            .Concat(order.Deliveries.Select(d => d.RecordedByUserId))
            .Concat(orderTickets.SelectMany(t => t.AssignedUserIds))
            .Concat(order.AssignedDesignerId is { } designerId ? [designerId] : Array.Empty<Guid>())
            .Distinct()
            .ToArray();

        var actorNames = await orders.GetUserNamesAsync(userIds, cancellationToken);

        var fileIds = order.Proofs.SelectMany(p => p.FileIds)
            .Concat(order.ApprovalLogs.Where(a => a.EvidenceFileId is not null).Select(a => a.EvidenceFileId!.Value))
            .Concat(order.Deliveries.Where(d => d.PhotoId is not null).Select(d => d.PhotoId!.Value))
            .Concat(order.Specifications.AttachmentIds ?? Array.Empty<Guid>())
            .Concat(orderTickets.SelectMany(t => t.PhotoFileIds))
            .Distinct()
            .ToArray();

        IReadOnlyDictionary<Guid, StoredFileSummaryDto>? filesById = null;
        if (fileIds.Length > 0)
        {
            var storedFiles = await files.FindByIdsAsync(fileIds, cancellationToken);
            filesById = storedFiles.ToDictionary(
                f => f.Id,
                f => new StoredFileSummaryDto(
                    f.Id,
                    f.OriginalName,
                    f.MimeType,
                    f.SizeBytes,
                    f.ThumbnailObjectKey is not null));
        }

        IReadOnlyList<TicketSummaryDto>? sampleTickets = orderTickets.Count > 0
            ? orderTickets
                .Where(t => t.Type == ProductionTicketType.Sample)
                .OrderBy(t => t.Revision)
                .ThenBy(t => t.CreatedAt)
                .Select(t => TicketDtoMapper.ToSummaryDto(t, actorNames, filesById))
                .ToList()
            : null;

        bool? depositSatisfied = null;
        if (billing is not null)
        {
            var paidAmount = await billing.GetPaidAmountByOrderAsync(order.Id, cancellationToken);
            depositSatisfied = DepositPolicy.IsSatisfied(order, paidAmount);
        }

        IReadOnlyList<LinkedOrderSummaryDto>? linkedOrders = null;
        if (orderLinks is not null)
        {
            linkedOrders = await orderLinks.GetLinkedOrdersAsync(order.Id, cancellationToken);
        }

        return OrderDtoMapper.ToDetailDto(
            order,
            clientName,
            actorNames,
            currentUser.Role,
            timeProvider.GetAddisAbabaToday(),
            currentUser.UserId,
            depositPolicy,
            filesById,
            sampleTickets,
            depositSatisfied,
            linkedOrders);
    }

    public static async Task<Result<OrderDetailDto>> ExecuteActionAsync(
        Guid orderId,
        string action,
        string permission,
        string? reason,
        int? rowVersion,
        ICurrentUser currentUser,
        IOrderRepository orders,
        IFileRepository files,
        IDepositPolicy depositPolicy,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        IBillingRepository? billing = null)
    {
        if (!currentUser.HasPermission(permission)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(orderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (rowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                action,
                new OrderActionContext(role, actorId, timeProvider.GetUtcNow(), reason));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class CreateOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IOrderNumberGenerator orderNumbers,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new CreateOrderValidator(timeProvider).Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        if (!await orders.ExistsClientAsync(command.ClientId, cancellationToken))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.ClientNotFound);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var orderNo = await orderNumbers.NextAsync(ct);
            var created = Order.Create(
                orderNo,
                command.ClientId,
                command.Title,
                command.Specifications?.ToDomain(),
                command.Deadline,
                command.PaymentTerms,
                OrderHandlerSupport.ToDomainLines(command.Lines!),
                actorId,
                timeProvider.GetUtcNow(),
                command.Priority,
                command.SampleRequired,
                command.DepositPercent,
                command.DepositGate,
                command.Discount);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(created.Error!);
            }

            var attachResult = await OrderHandlerSupport.AttachOrderFilesAsync(
                created.Value.Id,
                created.Value.Specifications.AttachmentIds,
                files,
                "specifications.attachmentIds",
                ct);
            if (!attachResult.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(attachResult.Error!);
            }

            await orders.AddAsync(created.Value, ct);
            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> createdPushes = [];
            if (notificationDispatcher is not null)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.OrderCreated,
                        new RecipientContext(),
                        new NotificationTemplateContext(OrderId: created.Value.Id, OrderNo: created.Value.OrderNo),
                        EntityType: "order",
                        EntityId: created.Value.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.OrderCreated}:{created.Value.Id}",
                        PersistInAppImmediately: true),
                    ct);
                createdPushes = dispatched.KeyedPushes;
            }

            await unitOfWork.SaveChangesAsync(ct);
            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], createdPushes, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                created.Value,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class UpdateOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        UpdateOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new UpdateOrderValidator(timeProvider).Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            if (order.ClientId != command.ClientId && !await orders.ExistsClientAsync(command.ClientId, ct))
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ClientNotFound);
            }

            var updated = order.Update(
                command.ClientId,
                command.Title,
                command.Specifications?.ToDomain(),
                command.Deadline,
                command.Priority,
                command.PaymentTerms,
                command.DepositPercent,
                command.DepositGate,
                command.SampleRequired,
                OrderHandlerSupport.ToDomainLines(command.Lines!),
                command.Discount);

            if (!updated.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(updated.Error!);
            }

            var attachResult = await OrderHandlerSupport.AttachOrderFilesAsync(
                order.Id,
                order.Specifications.AttachmentIds,
                files,
                "specifications.attachmentIds",
                ct);
            if (!attachResult.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(attachResult.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ListOrdersHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    TimeProvider timeProvider)
{
    public async Task<Result<PagedResult<OrderDto>>> HandleAsync(
        ListOrdersQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersView))
        {
            return Result.Failure<PagedResult<OrderDto>>(OrderErrors.Forbidden);
        }

        var today = timeProvider.GetAddisAbabaToday();
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var (items, total) = await orders.ListAsync(
            query.Status,
            query.Category,
            query.ClientId,
            query.Overdue,
            query.Query,
            today,
            page,
            pageSize,
            cancellationToken);

        var clientNames = await orders.GetClientNamesAsync(
            items.Select(o => o.ClientId).ToArray(),
            cancellationToken);

        var dtos = items
            .Select(o => OrderDtoMapper.ToDto(
                o,
                clientNames.TryGetValue(o.ClientId, out var clientName) ? clientName : string.Empty,
                today))
            .ToList();

        return Result.Success(new PagedResult<OrderDto>(dtos, total));
    }
}

public sealed class GetOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    TimeProvider timeProvider,
    IOrderLinkRepository? orderLinks = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        GetOrderQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersView))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(query.Id, cancellationToken);
        if (order is null)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
        }

        var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
            order,
            orders,
            files,
            currentUser,
            depositPolicy,
            timeProvider,
            cancellationToken,
            tickets,
            billing,
            orderLinks);
        return Result.Success(dto);
    }
}

public sealed class HoldOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public Task<Result<OrderDetailDto>> HandleAsync(
        HoldOrderCommand command,
        CancellationToken cancellationToken = default) =>
        OrderHandlerSupport.ExecuteActionAsync(
            command.Id,
            "hold",
            Permissions.OrdersHold,
            command.Reason,
            command.RowVersion,
            currentUser,
            orders,
            files,
            depositPolicy,
            unitOfWork,
            timeProvider,
            cancellationToken,
            billing);
}

public sealed class ResumeOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public Task<Result<OrderDetailDto>> HandleAsync(
        ResumeOrderCommand command,
        CancellationToken cancellationToken = default) =>
        OrderHandlerSupport.ExecuteActionAsync(
            command.Id,
            "resume",
            Permissions.OrdersHold,
            command.Reason,
            command.RowVersion,
            currentUser,
            orders,
            files,
            depositPolicy,
            unitOfWork,
            timeProvider,
            cancellationToken,
            billing);
}

public sealed class CancelOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    MaterialAllocator materialAllocator,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        CancelOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCancel)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                "cancel",
                new OrderActionContext(role, actorId, now, command.Reason));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            var orderTickets = await tickets.GetByOrderIdAsync(order.Id, ct);
            foreach (var ticket in orderTickets)
            {
                ticket.CloseOnCancel(now, command.Reason);
            }

            var payments = await billing.GetPaymentsByOrderAsync(order.Id, ct);
            var credit = await billing.GetCreditByOrderAsync(order.Id, ct);
            var refund = await billing.GetRefundDecisionByOrderAsync(order.Id, ct);
            var summary = PaymentRules.Calculate(order.TotalAmount, order.Status, payments, credit, refund, today);
            order.SetPaymentStatus(summary.Status);

            await materialAllocator.ReleaseAllForOrderAsync(order, actorId, now, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets: tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class DuplicateOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IOrderNumberGenerator orderNumbers,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        DuplicateOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var source = await orders.FindByIdAsync(command.Id, ct);
            if (source is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            var today = timeProvider.GetAddisAbabaToday();
            var deadline = source.Deadline < today ? today : source.Deadline;
            var lines = source.Lines
                .OrderBy(l => l.LineNo)
                .Select(l => new OrderLineInput(
                    l.Kind,
                    l.Description,
                    l.Quantity,
                    l.Unit,
                    l.UnitPrice,
                    l.SizeBreakdown))
                .ToList();

            var orderNo = await orderNumbers.NextAsync(ct);
            var created = Order.Create(
                orderNo,
                source.ClientId,
                source.Title,
                source.Specifications,
                deadline,
                source.PaymentTerms,
                lines,
                actorId,
                timeProvider.GetUtcNow(),
                source.Priority,
                source.SampleRequired,
                source.DepositPercent,
                source.DepositGate,
                source.Discount);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(created.Error!);
            }

            await orders.AddAsync(created.Value, ct);
            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> createdPushes = [];
            if (notificationDispatcher is not null)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.OrderCreated,
                        new RecipientContext(),
                        new NotificationTemplateContext(OrderId: created.Value.Id, OrderNo: created.Value.OrderNo),
                        EntityType: "order",
                        EntityId: created.Value.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.OrderCreated}:{created.Value.Id}",
                        PersistInAppImmediately: true),
                    ct);
                createdPushes = dispatched.KeyedPushes;
            }

            await unitOfWork.SaveChangesAsync(ct);
            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], createdPushes, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                created.Value,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class StartDesignHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IUserRepository users,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        StartDesignCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersStartDesign)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        if (command.DesignerId is { } designerId)
        {
            if (designerId == Guid.Empty)
            {
                return Result.Failure<OrderDetailDto>(ValidationErrors.For("designerId", "Designer id cannot be empty."));
            }

            var designer = await users.FindByIdAsync(designerId, cancellationToken);
            if (designer is null || !designer.IsActive || designer.Role != Domain.Users.Role.Designer)
            {
                return Result.Failure<OrderDetailDto>(ValidationErrors.For(
                    "designerId",
                    "Selected user must be an active designer."));
            }
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var paidAmount = await billing.GetPaidAmountByOrderAsync(order.Id, ct);
            var depositSatisfied = DepositPolicy.IsSatisfied(order, paidAmount);
            var applied = order.Apply(
                "start-design",
                new OrderActionContext(
                    role,
                    actorId,
                    timeProvider.GetUtcNow(),
                    DesignerId: command.DesignerId,
                    DepositSatisfied: depositSatisfied));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> assignedPushes = [];
            if (notificationDispatcher is not null && command.DesignerId is { } assignedDesignerId)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.DesignerAssigned,
                        new RecipientContext(AssignedDesignerId: assignedDesignerId),
                        new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.DesignerAssigned}:{order.Id}:{assignedDesignerId}",
                        PersistInAppImmediately: true),
                    ct);
                assignedPushes = dispatched.KeyedPushes;
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], assignedPushes, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class UploadProofHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        UploadProofCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersUploadProof)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var distinctIds = command.FileIds?
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToArray() ?? [];

            var applied = order.Apply(
                "upload-proof",
                new OrderActionContext(
                    role,
                    actorId,
                    timeProvider.GetUtcNow(),
                    FileIds: distinctIds));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            var attachResult = await OrderHandlerSupport.AttachOrderFilesAsync(
                order.Id,
                distinctIds,
                files,
                "fileIds",
                ct);
            if (!attachResult.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(attachResult.Error!);
            }

            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> proofPushes = [];
            if (notificationDispatcher is not null)
            {
                var proofNo = order.Proofs.Count;
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.ProofUploaded,
                        new RecipientContext(),
                        new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.ProofUploaded}:{order.Id}:v{proofNo}",
                        PersistInAppImmediately: true),
                    ct);
                proofPushes = dispatched.KeyedPushes;
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], proofPushes, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class MarkProofSharedHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        MarkProofSharedCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersLogDecision)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new MarkProofSharedValidator().Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                "mark-proof-shared",
                new OrderActionContext(
                    role,
                    actorId,
                    timeProvider.GetUtcNow(),
                    ShareChannel: command.Channel));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class LogDesignDecisionHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        LogDesignDecisionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersLogDecision)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new LogDesignDecisionValidator().Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var now = timeProvider.GetUtcNow();
            var effectiveReason = command.Decision == ClientDecision.Rejected
                ? (command.Reason ?? command.Notes)
                : command.Reason;
            var effectiveNotes = command.Notes
                ?? (command.Decision == ClientDecision.Rejected ? command.Reason : null);

            var applied = order.Apply(
                "log-design-decision",
                new OrderActionContext(
                    role,
                    actorId,
                    now,
                    Reason: effectiveReason,
                    Decision: command.Decision,
                    ClientContact: command.ClientContact,
                    Notes: effectiveNotes,
                    EvidenceFileId: command.EvidenceFileId,
                    RejectOutcome: command.Outcome));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            if (command.EvidenceFileId is { } evidenceFileId)
            {
                var attachResult = await OrderHandlerSupport.AttachOrderFilesAsync(
                    order.Id,
                    [evidenceFileId],
                    files,
                    "evidenceFileId",
                    ct);
                if (!attachResult.IsSuccess)
                {
                    return Result.Failure<OrderDetailDto>(attachResult.Error!);
                }
            }

            var newTickets = new List<ProductionTicket>();
            if (command.Decision == ClientDecision.Approved && order.SampleRequired)
            {
                var autoStarted = order.Apply(
                    "auto-start-sample",
                    new OrderActionContext(role, actorId, now));
                if (!autoStarted.IsSuccess)
                {
                    return Result.Failure<OrderDetailDto>(autoStarted.Error!);
                }

                foreach (var evt in autoStarted.Value.OfType<SampleTicketCreatedEvent>())
                {
                    var created = ProductionTicket.CreateSample(
                        evt.OrderId,
                        evt.OrderLineId,
                        evt.Floor,
                        now,
                        evt.Notes,
                        order.SampleRevisions);
                    if (!created.IsSuccess)
                    {
                        return Result.Failure<OrderDetailDto>(created.Error!);
                    }

                    newTickets.Add(created.Value);
                }

                if (newTickets.Count > 0)
                {
                    await tickets.AddRangeAsync(newTickets, ct);
                }
            }

            var pushesToSend = new List<(Guid UserId, NotificationPushDto Payload)>();
            if (notificationDispatcher is not null)
            {
                var logCount = order.ApprovalLogs.Count;
                var decisionDispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.ClientDecisionLogged,
                        new RecipientContext(
                            AssignedDesignerId: order.AssignedDesignerId,
                            GateType: NotificationGateType.Design),
                        new NotificationTemplateContext(
                            OrderId: order.Id,
                            OrderNo: order.OrderNo,
                            Detail: command.Decision?.ToString()),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.ClientDecisionLogged}:{order.Id}:design:{logCount}",
                        PersistInAppImmediately: true),
                    ct);
                pushesToSend.AddRange(decisionDispatched.KeyedPushes);

                if (command.Decision == ClientDecision.ChangesRequested && order.AssignedDesignerId is { } designerId)
                {
                    var changesDispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.DesignChangesRequested,
                            new RecipientContext(AssignedDesignerId: designerId),
                            new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                            EntityType: "order",
                            EntityId: order.Id,
                            DedupeKeyPrefix: $"{NotificationTypes.DesignChangesRequested}:{order.Id}:{logCount}",
                            PersistInAppImmediately: true),
                        ct);
                    pushesToSend.AddRange(changesDispatched.KeyedPushes);
                }

                foreach (var ticket in newTickets)
                {
                    var ticketDispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.TicketCreated,
                            new RecipientContext(TicketFloor: ticket.Floor, OrderFloor: ticket.Floor),
                            new NotificationTemplateContext(
                                OrderId: order.Id,
                                OrderNo: order.OrderNo,
                                TicketId: ticket.Id),
                            EntityType: "ticket",
                            EntityId: ticket.Id,
                            DedupeKeyPrefix: $"{NotificationTypes.TicketCreated}:{ticket.Id}",
                            PersistInAppImmediately: true),
                        ct);
                    pushesToSend.AddRange(ticketDispatched.KeyedPushes);
                }
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], pushesToSend, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class SelfAssignOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        SelfAssignOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersUploadProof)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var assigned = order.SelfAssign(actorId, role, actorId, timeProvider.GetUtcNow());
            if (!assigned.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(assigned.Error!);
            }

            IReadOnlyList<(Guid UserId, NotificationPushDto Payload)> assignedPushes = [];
            if (notificationDispatcher is not null)
            {
                var assignedId = order.AssignedDesignerId ?? actorId;
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.DesignerAssigned,
                        new RecipientContext(AssignedDesignerId: assignedId),
                        new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.DesignerAssigned}:{order.Id}:{assignedId}",
                        PersistInAppImmediately: true),
                    ct);
                assignedPushes = dispatched.KeyedPushes;
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], assignedPushes, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ListDesignQueueHandler(
    ICurrentUser currentUser,
    IOrderRepository orders)
{
    public async Task<Result<IReadOnlyList<DesignQueueItemDto>>> HandleAsync(
        ListDesignQueueQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersUploadProof)
            || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<IReadOnlyList<DesignQueueItemDto>>(OrderErrors.Forbidden);
        }

        var assigneeFilter = string.IsNullOrWhiteSpace(query.Assignee)
            ? "me"
            : query.Assignee.Trim().ToLowerInvariant();

        if (assigneeFilter is not ("me" or "unassigned" or "all"))
        {
            return Result.Failure<IReadOnlyList<DesignQueueItemDto>>(ValidationErrors.For(
                "assignee",
                "Assignee filter must be 'me', 'unassigned', or 'all'."));
        }

        var items = await orders.FindDesignQueueAsync(assigneeFilter, actorId, cancellationToken);

        var clientNames = await orders.GetClientNamesAsync(
            items.Select(o => o.ClientId).ToArray(),
            cancellationToken);

        var designerIds = items
            .Where(o => o.AssignedDesignerId is not null)
            .Select(o => o.AssignedDesignerId!.Value)
            .Distinct()
            .ToArray();

        var designerNames = designerIds.Length > 0
            ? await orders.GetUserNamesAsync(designerIds, cancellationToken)
            : new Dictionary<Guid, string>();

        IReadOnlyList<DesignQueueItemDto> dtos = items
            .Select(o => OrderDtoMapper.ToDesignQueueItemDto(
                o,
                clientNames.TryGetValue(o.ClientId, out var clientName) ? clientName : string.Empty,
                designerNames))
            .ToList();

        return Result.Success(dtos);
    }
}

public sealed class SkipSampleHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        SkipSampleCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersSkipSample)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                "skip-sample",
                new OrderActionContext(role, actorId, timeProvider.GetUtcNow(), Reason: command.Reason));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class MarkSamplePresentedHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        MarkSamplePresentedCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersLogDecision)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                "mark-sample-presented",
                new OrderActionContext(role, actorId, timeProvider.GetUtcNow()));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class LogSampleDecisionHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        LogSampleDecisionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersLogDecision)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new LogSampleDecisionValidator().Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var now = timeProvider.GetUtcNow();
            var effectiveReason = command.Decision == ClientDecision.Rejected
                ? (command.Reason ?? command.Notes)
                : command.Reason;
            var effectiveNotes = command.Notes
                ?? (command.Decision == ClientDecision.Rejected ? command.Reason : null);

            var applied = order.Apply(
                "log-sample-decision",
                new OrderActionContext(
                    role,
                    actorId,
                    now,
                    Reason: effectiveReason,
                    Decision: command.Decision,
                    ClientContact: command.ClientContact,
                    Notes: effectiveNotes,
                    EvidenceFileId: command.EvidenceFileId,
                    RejectOutcome: command.Outcome,
                    SampleScope: command.Scope,
                    TargetLineIds: command.LineIds));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            if (command.EvidenceFileId is { } evidenceFileId)
            {
                var attachResult = await OrderHandlerSupport.AttachOrderFilesAsync(
                    order.Id,
                    [evidenceFileId],
                    files,
                    "evidenceFileId",
                    ct);
                if (!attachResult.IsSuccess)
                {
                    return Result.Failure<OrderDetailDto>(attachResult.Error!);
                }
            }

            var reopenedTickets = new List<ProductionTicket>();
            foreach (var evt in applied.Value.OfType<SampleTicketCreatedEvent>())
            {
                var created = ProductionTicket.CreateSample(
                    evt.OrderId,
                    evt.OrderLineId,
                    evt.Floor,
                    now,
                    evt.Notes ?? command.Notes,
                    order.SampleRevisions);
                if (!created.IsSuccess)
                {
                    return Result.Failure<OrderDetailDto>(created.Error!);
                }

                reopenedTickets.Add(created.Value);
            }

            if (reopenedTickets.Count > 0)
            {
                await tickets.AddRangeAsync(reopenedTickets, ct);
            }

            var pushesToSend = new List<(Guid UserId, NotificationPushDto Payload)>();
            if (notificationDispatcher is not null)
            {
                var logCount = order.ApprovalLogs.Count;
                var orderFloor = order.Category == OrderCategory.Garment ? 6 : 2;
                var decisionDispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.ClientDecisionLogged,
                        new RecipientContext(
                            OrderFloor: orderFloor,
                            GateType: NotificationGateType.Sample),
                        new NotificationTemplateContext(
                            OrderId: order.Id,
                            OrderNo: order.OrderNo,
                            Detail: command.Decision?.ToString()),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.ClientDecisionLogged}:{order.Id}:sample:{logCount}",
                        PersistInAppImmediately: true),
                    ct);
                pushesToSend.AddRange(decisionDispatched.KeyedPushes);

                if (command.Decision == ClientDecision.Approved)
                {
                    var approvedDispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.SampleApproved,
                            new RecipientContext(),
                            new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                            EntityType: "order",
                            EntityId: order.Id,
                            DedupeKeyPrefix: $"{NotificationTypes.SampleApproved}:{order.Id}:{logCount}",
                            PersistInAppImmediately: true),
                        ct);
                    pushesToSend.AddRange(approvedDispatched.KeyedPushes);
                }

                foreach (var ticket in reopenedTickets)
                {
                    var ticketDispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.TicketCreated,
                            new RecipientContext(TicketFloor: ticket.Floor, OrderFloor: ticket.Floor),
                            new NotificationTemplateContext(
                                OrderId: order.Id,
                                OrderNo: order.OrderNo,
                                TicketId: ticket.Id),
                            EntityType: "ticket",
                            EntityId: ticket.Id,
                            DedupeKeyPrefix: $"{NotificationTypes.TicketCreated}:{ticket.Id}",
                            PersistInAppImmediately: true),
                        ct);
                    pushesToSend.AddRange(ticketDispatched.KeyedPushes);
                }
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], pushesToSend, ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class UpdateSampleRequiredHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IBillingRepository? billing = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        UpdateSampleRequiredCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var updated = order.UpdateSampleRequired(command.SampleRequired, timeProvider.GetUtcNow());
            if (!updated.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(updated.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class AuthorizeMassProductionHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IMaterialRepository materials,
    IStockRepository stock,
    MaterialAllocator materialAllocator,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        AuthorizeMassProductionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersAuthorizeProduction)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var now = timeProvider.GetUtcNow();
            var paidAmount = await billing.GetPaidAmountByOrderAsync(order.Id, ct);
            var applied = order.Apply(
                "authorize-mass-production",
                new OrderActionContext(
                    role,
                    actorId,
                    now,
                    DepositSatisfied: DepositPolicy.IsSatisfied(order, paidAmount)));
            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            var issued = await materialAllocator.IssueProductionMaterialsAsync(order, actorId, now, ct);
            if (!issued.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(issued.Error!);
            }

            var massTickets = new List<ProductionTicket>();
            foreach (var evt in applied.Value.OfType<MassTicketCreatedEvent>())
            {
                var created = ProductionTicket.CreateMass(
                    evt.OrderId,
                    evt.OrderLineId,
                    evt.Floor,
                    evt.TargetQty,
                    now);
                if (!created.IsSuccess)
                {
                    return Result.Failure<OrderDetailDto>(created.Error!);
                }

                massTickets.Add(created.Value);
            }

            if (massTickets.Count > 0)
            {
                await tickets.AddRangeAsync(massTickets, ct);
            }

            var ticketPushes = new List<(Guid UserId, NotificationPushDto Payload)>();
            if (notificationDispatcher is not null)
            {
                foreach (var ticket in massTickets)
                {
                    var ticketDispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.TicketCreated,
                            new RecipientContext(TicketFloor: ticket.Floor, OrderFloor: ticket.Floor),
                            new NotificationTemplateContext(
                                OrderId: order.Id,
                                OrderNo: order.OrderNo,
                                TicketId: ticket.Id),
                            EntityType: "ticket",
                            EntityId: ticket.Id,
                            DedupeKeyPrefix: $"{NotificationTypes.TicketCreated}:{ticket.Id}",
                            PersistInAppImmediately: true),
                        ct);
                    ticketPushes.AddRange(ticketDispatched.KeyedPushes);
                }
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], ticketPushes, ct);

            // Ensure materials/stock references remain available in DI even when no lines are issued.
            _ = materials;
            _ = stock;

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets,
                billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class GetAuthorizationPreviewHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IMaterialRepository materials,
    IStockRepository stock,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    TimeProvider timeProvider)
{
    public async Task<Result<AuthorizationPreviewDto>> HandleAsync(
        GetAuthorizationPreviewQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersAuthorizeProduction)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<AuthorizationPreviewDto>(OrderErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(query.Id, cancellationToken);
        if (order is null)
        {
            return Result.Failure<AuthorizationPreviewDto>(OrderErrors.NotFound);
        }

        var paidAmount = await billing.GetPaidAmountByOrderAsync(order.Id, cancellationToken);
        var depositSatisfied = DepositPolicy.IsSatisfied(order, paidAmount);
        var actions = OrderStateMachine.Actions(order, role, actorId, depositSatisfied);
        _ = depositPolicy;
        _ = timeProvider;

        var canAuthorize = actions.AllowedActions.Contains("authorize-mass-production", StringComparer.Ordinal);
        var blockingCodes = actions.BlockedActions
            .Where(b => string.Equals(b.Action, "authorize-mass-production", StringComparison.Ordinal))
            .Select(b => b.Code)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (!canAuthorize && blockingCodes.Count == 0)
        {
            blockingCodes.Add("ORDER_INVALID_TRANSITION");
        }

        var orderMaterials = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var pendingLines = orderMaterials
            .Where(l => l.Source == MaterialSource.Taza
                && l.Stage == MaterialStage.Production
                && l.ItemId is not null
                && l.LocationId is not null
                && l.ReservedQty > 0m)
            .ToList();

        var itemIds = pendingLines.Select(l => l.ItemId!.Value).Distinct().ToList();
        var locationIds = pendingLines.Select(l => l.LocationId!.Value).Distinct().ToList();
        var itemsById = itemIds.Count == 0
            ? new Dictionary<Guid, Item>()
            : await stock.GetItemsByIdsAsync(itemIds, cancellationToken);
        var locationsById = locationIds.Count == 0
            ? new Dictionary<Guid, Location>()
            : await stock.GetLocationsByIdsAsync(locationIds, cancellationToken);

        var previewLines = new List<AuthorizationPreviewLineDto>(pendingLines.Count);
        foreach (var line in pendingLines)
        {
            var itemId = line.ItemId!.Value;
            var locationId = line.LocationId!.Value;
            itemsById.TryGetValue(itemId, out var item);
            locationsById.TryGetValue(locationId, out var location);
            var itemLoc = item?.Locations.FirstOrDefault(l => l.LocationId == locationId);

            previewLines.Add(new AuthorizationPreviewLineDto(
                line.Id,
                line.OrderLineId,
                itemId,
                item?.Code ?? string.Empty,
                item?.NameEn ?? line.Description,
                item?.NameAm ?? line.Description,
                locationId,
                location?.Code ?? string.Empty,
                line.Unit,
                line.ReservedQty,
                itemLoc?.OnHand ?? 0m,
                itemLoc?.Reserved ?? 0m));
        }

        var previewTickets = order.Lines
            .Where(l => l.Kind is OrderLineKind.Print or OrderLineKind.Garment)
            .Select(l => new AuthorizationPreviewTicketDto(
                l.Id,
                l.Description,
                l.Kind == OrderLineKind.Garment ? 6 : 2,
                l.Quantity,
                l.Unit))
            .ToList();

        return Result.Success(new AuthorizationPreviewDto(
            order.Id,
            order.OrderNo,
            order.MaterialStatus.ToString(),
            canAuthorize,
            blockingCodes,
            previewLines,
            previewTickets));
    }
}

public sealed class RecordDeliveryHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        RecordDeliveryCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersDeliver)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var now = timeProvider.GetUtcNow();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            Guid[]? photoIds = command.PhotoId is { } photoId && photoId != Guid.Empty
                ? [photoId]
                : null;
            var attachResult = await OrderHandlerSupport.AttachOrderFilesAsync(
                order.Id,
                photoIds,
                files,
                "photoId",
                ct);
            if (!attachResult.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(attachResult.Error!);
            }

            var applied = order.Apply(
                "record-delivery",
                new OrderActionContext(
                    role,
                    actorId,
                    now,
                    Notes: command.Notes,
                    DeliveryLines: command.Lines,
                    ReceiverName: command.ReceiverName,
                    ReceiverPhone: command.ReceiverPhone,
                    DeliveredAt: command.DeliveredAt,
                    DeliveryPhotoId: command.PhotoId));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets: tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class CloseOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IFileRepository files,
    ITicketRepository tickets,
    IDepositPolicy depositPolicy,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        CloseOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersClose)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var now = timeProvider.GetUtcNow();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                "close-order",
                new OrderActionContext(role, actorId, now, command.Reason));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                files,
                currentUser,
                depositPolicy,
                timeProvider,
                ct,
                tickets: tickets,
                billing: billing);
            return Result.Success(dto);
        }, cancellationToken);
    }
}
