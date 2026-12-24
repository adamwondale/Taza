using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Clients;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Orders;
using Taza.Domain.Billing;
using Taza.Domain.Common;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Features.Billing;

internal static class BillingErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to access billing.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "Order or payment was not found.");
}

internal static class BillingSupport
{
    public static async Task<PaymentSummary> RecalculateAndApplyReadyForDeliveryAsync(
        Order order,
        IBillingRepository billing,
        Role actorRole,
        Guid actorId,
        DateTimeOffset now,
        DateOnly today,
        CancellationToken cancellationToken,
        NotificationDispatcher? notificationDispatcher = null,
        List<(Guid UserId, NotificationPushDto Payload)>? readyPushes = null)
    {
        var payments = await billing.GetPaymentsByOrderAsync(order.Id, cancellationToken);
        var credit = await billing.GetCreditByOrderAsync(order.Id, cancellationToken);
        var refund = await billing.GetRefundDecisionByOrderAsync(order.Id, cancellationToken);

        var summary = PaymentRules.Calculate(
            order.TotalAmount,
            order.Status,
            payments,
            credit,
            refund,
            today);

        order.SetPaymentStatus(summary.Status);

        if (order.Status == OrderStatus.ProductionCompleted
            && summary.Status is PaymentStatus.Paid or PaymentStatus.CreditAuthorized)
        {
            var applied = order.Apply(
                "auto-ready-for-delivery",
                new OrderActionContext(actorRole, actorId, now));
            if (applied.IsSuccess
                && order.Status == OrderStatus.ReadyForDelivery
                && notificationDispatcher is not null)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.ReadyForDelivery,
                        new RecipientContext(),
                        new NotificationTemplateContext(OrderId: order.Id, OrderNo: order.OrderNo),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.ReadyForDelivery}:{order.Id}",
                        PersistInAppImmediately: true),
                    cancellationToken);
                readyPushes?.AddRange(dispatched.KeyedPushes);
            }
        }

        return summary;
    }

    public static async Task<OrderBillingDto> BuildBillingDtoAsync(
        Order order,
        IOrderRepository orders,
        IBillingRepository billing,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var invoices = await billing.GetInvoicesByOrderAsync(order.Id, cancellationToken);
        var payments = await billing.GetPaymentsByOrderAsync(order.Id, cancellationToken);
        var credit = await billing.GetCreditByOrderAsync(order.Id, cancellationToken);
        var refund = await billing.GetRefundDecisionByOrderAsync(order.Id, cancellationToken);

        var summary = PaymentRules.Calculate(
            order.TotalAmount,
            order.Status,
            payments,
            credit,
            refund,
            timeProvider.GetAddisAbabaToday());

        var userIds = invoices.Select(i => i.CreatedByUserId)
            .Concat(payments.Select(p => p.RecordedByUserId))
            .Concat(payments.SelectMany(p => p.ChequeEvents).Select(e => e.RecordedByUserId))
            .Concat(credit is not null ? [credit.AuthorizedByUserId] : Array.Empty<Guid>())
            .Concat(refund is not null ? [refund.DecidedByUserId] : Array.Empty<Guid>())
            .Distinct()
            .ToArray();

        var names = userIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await orders.GetUserNamesAsync(userIds, cancellationToken);

        string NameOf(Guid id) => names.TryGetValue(id, out var name) ? name : string.Empty;

        var invoiceDtos = invoices
            .OrderBy(i => i.CreatedAt)
            .ThenBy(i => i.Id)
            .Select(i => new InvoiceDto(
                i.Id,
                i.OrderId,
                i.Type,
                i.Amount,
                i.VatAmount,
                i.WithholdingAmount,
                i.FiscalReceiptNo,
                i.CreatedByUserId,
                NameOf(i.CreatedByUserId),
                i.CreatedAt))
            .ToList();

        var paymentDtos = payments
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .Select(p => new PaymentDto(
                p.Id,
                p.OrderId,
                p.Amount,
                p.Method,
                p.Reference,
                p.BankName,
                p.ChequeNo,
                p.ReceivedAt,
                p.AttachmentId,
                p.ReversalOfPaymentId,
                p.Reason,
                p.RecordedByUserId,
                NameOf(p.RecordedByUserId),
                p.CreatedAt,
                p.GetCurrentChequeStatus(),
                p.ChequeEvents
                    .OrderBy(e => e.RecordedAt)
                    .ThenBy(e => e.Id)
                    .Select(e => new ChequeEventDto(
                        e.Id,
                        e.PaymentId,
                        e.Status,
                        e.Reason,
                        e.RecordedByUserId,
                        NameOf(e.RecordedByUserId),
                        e.RecordedAt))
                    .ToList()))
            .ToList();

        var creditDto = credit is null
            ? null
            : new CreditAuthorizationDto(
                credit.Id,
                credit.OrderId,
                credit.Amount,
                credit.DueDate,
                credit.Note,
                credit.AuthorizedByUserId,
                NameOf(credit.AuthorizedByUserId),
                credit.AuthorizedAt);

        var refundDto = refund is null
            ? null
            : new RefundDecisionDto(
                refund.Id,
                refund.OrderId,
                refund.Decision,
                refund.Reason,
                refund.RefundPaymentId,
                refund.DecidedByUserId,
                NameOf(refund.DecidedByUserId),
                refund.DecidedAt);

        return new OrderBillingDto(
            order.Id,
            order.TotalAmount,
            summary.Paid,
            summary.Pending,
            summary.Balance,
            summary.Collectable,
            summary.Status,
            invoiceDtos,
            paymentDtos,
            creditDto,
            refundDto);
    }
}

public sealed class GetOrderBillingHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IBillingRepository billing,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderBillingDto>> HandleAsync(
        GetOrderBillingQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.PricesView))
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(query.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
        }

        var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, cancellationToken);
        return Result.Success(dto);
    }
}

public sealed class CreateInvoiceHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly CreateInvoiceValidator Validator = new();

    public async Task<Result<OrderBillingDto>> HandleAsync(
        CreateInvoiceCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.InvoicesCreate) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderBillingDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var existingInvoices = await billing.GetInvoicesByOrderAsync(order.Id, ct);
            var created = Invoice.Create(
                order.Id,
                order.Status,
                order.TotalAmount,
                existingInvoices,
                command.Type,
                command.Amount,
                command.VatAmount,
                command.WithholdingAmount,
                command.FiscalReceiptNo,
                actorId,
                timeProvider.GetUtcNow());

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderBillingDto>(created.Error!);
            }

            await billing.AddInvoiceAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class RecordPaymentHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    private static readonly RecordPaymentValidator Validator = new();

    public async Task<Result<OrderBillingDto>> HandleAsync(
        RecordPaymentCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.PaymentsRecord)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderBillingDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                return Result.Failure<OrderBillingDto>(new DomainError(
                    "ORDER_LOCKED",
                    "Payments cannot be recorded on a cancelled order."));
            }

            var payments = await billing.GetPaymentsByOrderAsync(order.Id, ct);
            var credit = await billing.GetCreditByOrderAsync(order.Id, ct);
            var refund = await billing.GetRefundDecisionByOrderAsync(order.Id, ct);
            var currentSummary = PaymentRules.Calculate(order.TotalAmount, order.Status, payments, credit, refund, today);

            var created = Payment.CreateReceipt(
                order.Id,
                command.Amount,
                currentSummary.Collectable,
                command.Method,
                command.Reference,
                command.BankName,
                command.ChequeNo,
                command.ReceivedAt == default ? now : command.ReceivedAt,
                command.AttachmentId,
                actorId,
                now);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderBillingDto>(created.Error!);
            }

            await billing.AddPaymentAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var pushesToSend = new List<(Guid UserId, NotificationPushDto Payload)>();
            if (notificationDispatcher is not null && command.Method != PaymentMethod.Cheque)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.PaymentReceived,
                        new RecipientContext(),
                        new NotificationTemplateContext(
                            OrderId: order.Id,
                            OrderNo: order.OrderNo,
                            Amount: command.Amount),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.PaymentReceived}:{created.Value.Id}",
                        PersistInAppImmediately: true),
                    ct);
                pushesToSend.AddRange(dispatched.KeyedPushes);
            }

            await BillingSupport.RecalculateAndApplyReadyForDeliveryAsync(
                order,
                billing,
                role,
                actorId,
                now,
                today,
                ct,
                notificationDispatcher,
                pushesToSend);
            await unitOfWork.SaveChangesAsync(ct);
            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], pushesToSend, ct);

            var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ReversePaymentHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly ReversePaymentValidator Validator = new();

    public async Task<Result<OrderBillingDto>> HandleAsync(
        ReversePaymentCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.PaymentsReverse)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderBillingDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var original = await billing.GetPaymentByIdAsync(command.PaymentId, ct);
            if (original is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var order = await orders.LockByIdAsync(original.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var reversal = Payment.CreateReversal(original, command.Reason, actorId, now);
            if (!reversal.IsSuccess)
            {
                return Result.Failure<OrderBillingDto>(reversal.Error!);
            }

            await billing.AddPaymentAsync(reversal.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
            await BillingSupport.RecalculateAndApplyReadyForDeliveryAsync(order, billing, role, actorId, now, today, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class AddChequeEventHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IBillingRepository billing,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    private static readonly AddChequeEventValidator Validator = new();

    public async Task<Result<OrderBillingDto>> HandleAsync(
        AddChequeEventCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.PaymentsRecord)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderBillingDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var payment = await billing.GetPaymentByIdAsync(command.PaymentId, ct);
            if (payment is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var order = await orders.LockByIdAsync(payment.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var appended = payment.AppendChequeEvent(command.Status, command.Reason, actorId, now);
            if (!appended.IsSuccess)
            {
                return Result.Failure<OrderBillingDto>(appended.Error!);
            }

            await billing.AddChequeEventAsync(appended.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var chequePushes = new List<(Guid UserId, NotificationPushDto Payload)>();
            await BillingSupport.RecalculateAndApplyReadyForDeliveryAsync(
                order,
                billing,
                role,
                actorId,
                now,
                today,
                ct,
                notificationDispatcher,
                chequePushes);

            if (command.Status == ChequeStatus.Cleared && notificationDispatcher is not null)
            {
                var dispatched = await notificationDispatcher.EnqueueEventAsync(
                    new NotificationDispatchRequest(
                        NotificationTypes.PaymentReceived,
                        new RecipientContext(),
                        new NotificationTemplateContext(
                            OrderId: order.Id,
                            OrderNo: order.OrderNo,
                            Amount: payment.Amount),
                        EntityType: "order",
                        EntityId: order.Id,
                        DedupeKeyPrefix: $"{NotificationTypes.PaymentReceived}:{payment.Id}:cleared",
                        PersistInAppImmediately: true),
                    ct);
                chequePushes.AddRange(dispatched.KeyedPushes);
            }

            if (command.Status == ChequeStatus.Bounced)
            {
                if (notificationDispatcher is not null)
                {
                    var dispatched = await notificationDispatcher.EnqueueEventAsync(
                        new NotificationDispatchRequest(
                            NotificationTypes.ChequeBounced,
                            new RecipientContext(),
                            new NotificationTemplateContext(
                                OrderId: order.Id,
                                OrderNo: order.OrderNo,
                                Amount: payment.Amount,
                                Detail: command.Reason?.Trim()),
                            EntityType: "order",
                            EntityId: order.Id,
                            PersistInAppImmediately: true),
                        ct);
                    chequePushes.AddRange(dispatched.KeyedPushes);
                }
                else
                {
                    var recipients = await notifications.GetChequeBouncedRecipientIdsAsync(ct);
                    if (recipients.Count > 0)
                    {
                        var body = $"Order {order.OrderNo}: cheque {payment.ChequeNo ?? payment.Reference} ({payment.Amount:0.00} ETB) bounced. Reason: {command.Reason!.Trim()}";
                        var alerts = recipients
                            .Distinct()
                            .Select(userId => Notification.Create(
                                userId,
                                "cheque_bounced",
                                "Cheque bounced",
                                body,
                                "order",
                                order.Id,
                                now))
                            .ToList();
                        await notifications.AddRangeAsync(alerts, ct);
                    }
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], chequePushes, ct);

            var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class AuthorizeCreditHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IClientRepository clients,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    NotificationDispatcher? notificationDispatcher = null,
    INotificationPusher? notificationPusher = null)
{
    private static readonly AuthorizeCreditValidator Validator = new();

    public async Task<Result<OrderBillingDto>> HandleAsync(
        AuthorizeCreditCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersAuthorizeCredit)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderBillingDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var client = await clients.FindByIdAsync(order.ClientId, ct);
            if (client is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var payments = await billing.GetPaymentsByOrderAsync(order.Id, ct);
            var existingCredit = await billing.GetCreditByOrderAsync(order.Id, ct);
            var refund = await billing.GetRefundDecisionByOrderAsync(order.Id, ct);
            var summary = PaymentRules.Calculate(order.TotalAmount, order.Status, payments, existingCredit, refund, today);

            var otherExposure = await billing.GetClientCreditExposureAsync(client.Id, excludeOrderId: order.Id, ct);
            var created = CreditAuthorization.Create(
                order.Id,
                command.Amount,
                summary.Balance,
                command.DueDate,
                command.Note,
                client.CreditLimit,
                otherExposure,
                actorId,
                now);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderBillingDto>(created.Error!);
            }

            await billing.AddCreditAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
            var readyPushes = new List<(Guid UserId, NotificationPushDto Payload)>();
            await BillingSupport.RecalculateAndApplyReadyForDeliveryAsync(
                order,
                billing,
                role,
                actorId,
                now,
                today,
                ct,
                notificationDispatcher,
                readyPushes);
            await unitOfWork.SaveChangesAsync(ct);
            await NotificationDispatcher.PushAllSafeAsync(notificationPusher, [], readyPushes, ct);

            var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class RecordRefundDecisionHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IBillingRepository billing,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly RecordRefundDecisionValidator Validator = new();

    public async Task<Result<OrderBillingDto>> HandleAsync(
        RecordRefundDecisionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.PaymentsRecord)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderBillingDto>(BillingErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderBillingDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.LockByIdAsync(command.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderBillingDto>(BillingErrors.NotFound);
            }

            var created = RefundDecision.Create(
                order.Id,
                command.Decision,
                command.Reason,
                command.RefundPaymentId,
                actorId,
                now);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderBillingDto>(created.Error!);
            }

            await billing.AddRefundDecisionAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
            await BillingSupport.RecalculateAndApplyReadyForDeliveryAsync(order, billing, role, actorId, now, today, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await BillingSupport.BuildBillingDtoAsync(order, orders, billing, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ListReceivablesHandler(
    ICurrentUser currentUser,
    IBillingRepository billing,
    TimeProvider timeProvider)
{
    public async Task<Result<IReadOnlyList<ReceivableItemDto>>> HandleAsync(
        ListReceivablesQuery query,
        CancellationToken cancellationToken = default)
    {
        _ = query;
        if (!currentUser.HasPermission(Permissions.PricesView))
        {
            return Result.Failure<IReadOnlyList<ReceivableItemDto>>(BillingErrors.Forbidden);
        }

        var today = timeProvider.GetAddisAbabaToday();
        var records = await billing.ListReceivablesAsync(today, cancellationToken);

        IReadOnlyList<ReceivableItemDto> dtos = records
            .Select(r => new ReceivableItemDto(
                r.OrderId,
                r.OrderNo,
                r.ClientId,
                r.ClientName,
                r.OrderStatus,
                r.PaymentStatus,
                r.CreditAmount,
                r.Balance,
                r.DueDate,
                r.IsOverdue))
            .ToList();

        return Result.Success(dtos);
    }
}
