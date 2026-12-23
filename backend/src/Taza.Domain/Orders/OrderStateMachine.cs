using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Domain.Orders;

public sealed record OrderActionContext(
    Role Role,
    Guid UserId,
    DateTimeOffset At,
    string? Reason = null,
    Guid? DesignerId = null,
    IReadOnlyList<Guid>? FileIds = null,
    ShareChannel? ShareChannel = null,
    ClientDecision? Decision = null,
    string? ClientContact = null,
    string? Notes = null,
    Guid? EvidenceFileId = null,
    DesignRejectOutcome? RejectOutcome = null,
    bool DepositSatisfied = true,
    SampleChangeScope? SampleScope = null,
    IReadOnlyList<Guid>? TargetLineIds = null,
    int? TicketFloor = null,
    bool TicketHasPhoto = false,
    bool IsTicketAssignedToActor = false,
    bool AllSampleTicketsReady = true,
    decimal TicketGoodQty = 0m,
    decimal TicketTargetQty = 0m,
    bool AllMassTicketsCompleted = true,
    IReadOnlyList<DeliveryLineInput>? DeliveryLines = null,
    string? ReceiverName = null,
    string? ReceiverPhone = null,
    DateTimeOffset? DeliveredAt = null,
    Guid? DeliveryPhotoId = null);

public sealed record BlockedAction(string Action, string Code);

public sealed record OrderActionsResult(
    IReadOnlyList<string> AllowedActions,
    IReadOnlyList<BlockedAction> BlockedActions);

public abstract record OrderDomainEvent;

public sealed record OrderStatusChangedEvent(
    Guid OrderId,
    OrderStatus FromStatus,
    OrderStatus ToStatus,
    string Action,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;

public sealed record SampleTicketCreatedEvent(
    Guid OrderId,
    Guid OrderLineId,
    int Floor,
    string? Notes = null) : OrderDomainEvent;

public sealed record SampleWaivedEvent(
    Guid OrderId,
    string Reason,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;

public sealed record SampleReadyEvent(
    Guid OrderId,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;

public sealed record MassProductionAuthorizedEvent(
    Guid OrderId,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;

public sealed record MassTicketCreatedEvent(
    Guid OrderId,
    Guid OrderLineId,
    int Floor,
    decimal TargetQty) : OrderDomainEvent;

public sealed record ProductionCompletedEvent(
    Guid OrderId,
    Guid UserId,
    DateTimeOffset At) : OrderDomainEvent;

/// <summary>
/// Static, data-driven order transition metadata from docs/02-backend-guide.md §5.
/// P01 declares the full 18-transition action-to-role table; P03 activates runtime
/// <c>Apply</c> and <c>Actions</c> for <c>hold</c>, <c>resume</c>, and <c>cancel</c>;
/// P04 activates Gate 1 design and approval rules.
/// </summary>
public static class OrderStateMachine
{
    private static readonly DefaultDepositPolicy DefaultDepositPolicyInstance = new();

    private sealed record OrderGuardContext(Role Role, Guid? UserId, bool DepositSatisfied);

    private sealed record ActiveRule(
        string Action,
        Func<Order, bool> CanApplyFrom,
        IReadOnlySet<Role> AllowedRoles,
        Func<Order, OrderGuardContext, DomainError?>? EvaluateStateGuard,
        Func<OrderActionContext, DomainError?>? EvaluateInputGuard,
        Func<Order, OrderActionContext, Result>? ExecuteSideEffects,
        Func<Order, OrderActionContext, (OrderStatus ToStatus, OrderStatus? PreviousStatus, string? Note)> ComputeTarget,
        bool IsSystemAction = false,
        Func<Order, OrderActionContext, IReadOnlyList<OrderDomainEvent>>? EmitEvents = null);

    /// <param name="FromStatus">
    /// Source status. <c>null</c> means "new order" for <c>create</c> and "any active status"
    /// for <c>hold</c>; <c>resume</c> uses <c>OnHold</c>.
    /// </param>
    /// <param name="ToStatus">
    /// Target status. <c>null</c> means "restore the previous status" (<c>resume</c>).
    /// </param>
    public sealed record OrderTransitionMetadata(
        string Action,
        OrderStatus? FromStatus,
        OrderStatus? ToStatus,
        IReadOnlySet<Role> AllowedRoles,
        bool IsSystemAction);

    public static IReadOnlyDictionary<string, OrderTransitionMetadata> Transitions { get; } =
        BuildTransitions();

    private static readonly IReadOnlyList<ActiveRule> ActiveRules = BuildActiveRules();

    private static readonly IReadOnlyDictionary<string, ActiveRule> ActiveRulesByAction =
        ActiveRules.ToDictionary(r => r.Action, StringComparer.Ordinal);

    public static Result<IReadOnlyList<OrderDomainEvent>> Apply(
        Order order,
        string action,
        OrderActionContext context)
    {
        if (string.IsNullOrWhiteSpace(action)
            || !ActiveRulesByAction.TryGetValue(action, out var rule)
            || !rule.CanApplyFrom(order))
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(new DomainError(
                "ORDER_INVALID_TRANSITION",
                $"Action '{action}' is not valid from status '{order.Status}'."));
        }

        if (!rule.IsSystemAction && !rule.AllowedRoles.Contains(context.Role))
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(new DomainError(
                "AUTH_FORBIDDEN",
                $"Role '{context.Role}' is not permitted to execute '{action}'."));
        }

        var stateGuardError = rule.EvaluateStateGuard?.Invoke(
            order,
            new OrderGuardContext(context.Role, context.UserId, context.DepositSatisfied));
        if (stateGuardError is not null)
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(stateGuardError);
        }

        var inputGuardError = rule.EvaluateInputGuard?.Invoke(context);
        if (inputGuardError is not null)
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(inputGuardError);
        }

        if (rule.ExecuteSideEffects is not null)
        {
            var sideEffectResult = rule.ExecuteSideEffects(order, context);
            if (!sideEffectResult.IsSuccess)
            {
                return Result.Failure<IReadOnlyList<OrderDomainEvent>>(sideEffectResult.Error!);
            }
        }

        var (toStatus, previousStatus, note) = rule.ComputeTarget(order, context);
        var fromStatus = order.TransitionTo(
            toStatus,
            previousStatus,
            rule.Action,
            context.UserId,
            note,
            context.At);

        var eventList = new List<OrderDomainEvent>
        {
            new OrderStatusChangedEvent(
                order.Id,
                fromStatus,
                toStatus,
                rule.Action,
                context.UserId,
                context.At),
        };

        if (rule.EmitEvents is not null)
        {
            eventList.AddRange(rule.EmitEvents(order, context));
        }

        return Result.Success<IReadOnlyList<OrderDomainEvent>>(eventList);
    }

    public static OrderActionsResult Actions(Order order, Role role) =>
        Actions(order, role, userId: null, depositPolicy: null);

    public static OrderActionsResult Actions(
        Order order,
        Role role,
        Guid? userId,
        IDepositPolicy? depositPolicy = null)
    {
        var depositSatisfied = (depositPolicy ?? DefaultDepositPolicyInstance).IsSatisfied(order);
        return Actions(order, role, userId, depositSatisfied);
    }

    public static OrderActionsResult Actions(
        Order order,
        Role role,
        Guid? userId,
        bool depositSatisfied)
    {
        var allowed = new List<string>();
        var blocked = new List<BlockedAction>();
        var guardContext = new OrderGuardContext(role, userId, depositSatisfied);

        foreach (var rule in ActiveRules)
        {
            if (!rule.CanApplyFrom(order) || !rule.AllowedRoles.Contains(role))
            {
                continue;
            }

            var stateGuardError = rule.EvaluateStateGuard?.Invoke(order, guardContext);
            if (stateGuardError is null)
            {
                allowed.Add(rule.Action);
            }
            else
            {
                blocked.Add(new BlockedAction(rule.Action, stateGuardError.Code));
            }
        }

        return new OrderActionsResult(allowed, blocked);
    }

    private static IReadOnlyList<ActiveRule> BuildActiveRules() =>
        [
            new ActiveRule(
                Action: "start-design",
                CanApplyFrom: static order => order.Status == OrderStatus.PendingReview,
                AllowedRoles: Transitions["start-design"].AllowedRoles,
                EvaluateStateGuard: static (order, guard) =>
                    !guard.DepositSatisfied
                    && order.PaymentTerms is not (PaymentTerms.OnDelivery or PaymentTerms.Credit)
                    && order.DepositGate == DepositGate.BeforeDesign
                        ? new DomainError(
                            "ORDER_DEPOSIT_NOT_RECEIVED",
                            "Deposit payment must be received before starting design.")
                        : null,
                EvaluateInputGuard: static ctx => ctx.DesignerId == Guid.Empty
                    ? new DomainError("VALIDATION_FAILED", "Designer id cannot be empty.")
                    : null,
                ExecuteSideEffects: static (order, ctx) =>
                {
                    order.AssignDesigner(ctx.DesignerId);
                    return Result.Success();
                },
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.DesignInProgress,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Reason) ? null : ctx.Reason.Trim())),

            new ActiveRule(
                Action: "upload-proof",
                CanApplyFrom: static order => order.Status == OrderStatus.DesignInProgress,
                AllowedRoles: Transitions["upload-proof"].AllowedRoles,
                EvaluateStateGuard: static (order, guard) =>
                    guard.Role == Role.Designer
                    && (guard.UserId is null
                        || guard.UserId == Guid.Empty
                        || order.AssignedDesignerId != guard.UserId.Value)
                        ? new DomainError(
                            "ORDER_NOT_ASSIGNED",
                            "Order is not assigned to the current designer.")
                        : null,
                EvaluateInputGuard: static ctx =>
                    ctx.FileIds is null || !ctx.FileIds.Any(id => id != Guid.Empty)
                        ? new DomainError("ORDER_PROOF_FILE_REQUIRED", "At least one proof file is required.")
                        : null,
                ExecuteSideEffects: static (order, ctx) =>
                    order.AddProof(ctx.UserId, ctx.FileIds!, ctx.At),
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.ProofUploaded,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Notes) ? null : ctx.Notes.Trim())),

            new ActiveRule(
                Action: "mark-proof-shared",
                CanApplyFrom: static order => order.Status == OrderStatus.ProofUploaded,
                AllowedRoles: Transitions["mark-proof-shared"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx => ctx.ShareChannel is null
                    ? new DomainError("VALIDATION_FAILED", "Share channel is required.")
                    : null,
                ExecuteSideEffects: static (order, ctx) =>
                    order.MarkProofShared(ctx.ShareChannel!.Value, ctx.UserId, ctx.At),
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.AwaitingDesignApproval,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Notes) ? ctx.ShareChannel!.Value.ToString() : ctx.Notes.Trim())),

            new ActiveRule(
                Action: "log-design-decision",
                CanApplyFrom: static order => order.Status == OrderStatus.AwaitingDesignApproval,
                AllowedRoles: Transitions["log-design-decision"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: ValidateDesignDecisionInput,
                ExecuteSideEffects: static (order, ctx) =>
                {
                    var latestSharedProofId = order.GetLatestSharedProofId();
                    order.RecordDesignDecisionLog(
                        latestSharedProofId,
                        ctx.Decision!.Value,
                        ctx.ClientContact,
                        ctx.Notes,
                        ctx.EvidenceFileId,
                        ctx.UserId,
                        ctx.At);

                    if (ctx.Decision == ClientDecision.Approved)
                    {
                        return order.ApproveLatestSharedProof();
                    }

                    if (ctx.Decision == ClientDecision.ChangesRequested)
                    {
                        order.IncrementDesignRevisions();
                    }

                    return Result.Success();
                },
                ComputeTarget: static (order, ctx) => ctx.Decision!.Value switch
                {
                    ClientDecision.Approved => (
                        OrderStatus.DesignApproved,
                        null,
                        string.IsNullOrWhiteSpace(ctx.Notes)
                            ? (string.IsNullOrWhiteSpace(ctx.ClientContact) ? null : ctx.ClientContact.Trim())
                            : ctx.Notes.Trim()),
                    ClientDecision.ChangesRequested => (
                        OrderStatus.DesignInProgress,
                        null,
                        ctx.Notes!.Trim()),
                    ClientDecision.Rejected when ctx.RejectOutcome == DesignRejectOutcome.Hold => (
                        OrderStatus.OnHold,
                        order.Status,
                        ctx.Reason!.Trim()),
                    ClientDecision.Rejected when ctx.RejectOutcome == DesignRejectOutcome.Cancel => (
                        OrderStatus.Cancelled,
                        null,
                        ctx.Reason!.Trim()),
                    _ => throw new InvalidOperationException($"Unsupported decision '{ctx.Decision}'."),
                }),

            new ActiveRule(
                Action: "auto-start-sample",
                CanApplyFrom: static order => order.Status == OrderStatus.DesignApproved && order.SampleRequired,
                AllowedRoles: Transitions["auto-start-sample"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: null,
                ExecuteSideEffects: null,
                ComputeTarget: static (_, _) => (OrderStatus.SampleInProduction, null, null),
                IsSystemAction: true,
                EmitEvents: static (order, _) => BuildSampleTicketEvents(order, targetLineIds: null, notes: null)),

            new ActiveRule(
                Action: "skip-sample",
                CanApplyFrom: static order => order.Status == OrderStatus.DesignApproved && !order.SampleRequired,
                AllowedRoles: Transitions["skip-sample"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx => string.IsNullOrWhiteSpace(ctx.Reason)
                    ? new DomainError("ORDER_REASON_REQUIRED", "A reason is required to waive the sample.")
                    : null,
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.SampleApproved,
                    null,
                    $"Sample waived: {ctx.Reason!.Trim()}"),
                EmitEvents: static (order, ctx) =>
                [
                    new SampleWaivedEvent(order.Id, ctx.Reason!.Trim(), ctx.UserId, ctx.At),
                ]),

            new ActiveRule(
                Action: "mark-sample-ready",
                CanApplyFrom: static order => order.Status == OrderStatus.SampleInProduction,
                AllowedRoles: Transitions["mark-sample-ready"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx =>
                {
                    if ((ctx.Role is Role.PrintLead or Role.PrintOperator) && ctx.TicketFloor == 6)
                    {
                        return new DomainError(
                            "AUTH_FORBIDDEN",
                            "Print floor staff cannot work on garment tickets.");
                    }

                    if ((ctx.Role is Role.GarmentLead or Role.GarmentOperator) && ctx.TicketFloor == 2)
                    {
                        return new DomainError(
                            "AUTH_FORBIDDEN",
                            "Garment floor staff cannot work on print tickets.");
                    }

                    if ((ctx.Role is Role.PrintOperator or Role.GarmentOperator) && !ctx.IsTicketAssignedToActor)
                    {
                        return new DomainError(
                            "AUTH_FORBIDDEN",
                            "Operator must be assigned to the ticket to mark it ready.");
                    }

                    if (!ctx.TicketHasPhoto)
                    {
                        return new DomainError(
                            "ORDER_SAMPLE_PHOTO_REQUIRED",
                            "At least one sample photo is required before marking the sample ready.");
                    }

                    return null;
                },
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (
                    ctx.AllSampleTicketsReady ? OrderStatus.SampleReady : OrderStatus.SampleInProduction,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Notes) ? null : ctx.Notes.Trim()),
                EmitEvents: static (order, ctx) => ctx.AllSampleTicketsReady
                    ? [new SampleReadyEvent(order.Id, ctx.UserId, ctx.At)]
                    : []),

            new ActiveRule(
                Action: "mark-sample-presented",
                CanApplyFrom: static order => order.Status == OrderStatus.SampleReady,
                AllowedRoles: Transitions["mark-sample-presented"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: null,
                ExecuteSideEffects: static (order, ctx) =>
                {
                    order.RecordSamplePresentedLog(ctx.UserId, ctx.At);
                    return Result.Success();
                },
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.AwaitingSampleApproval,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Notes) ? null : ctx.Notes.Trim())),

            new ActiveRule(
                Action: "log-sample-decision",
                CanApplyFrom: static order => order.Status == OrderStatus.AwaitingSampleApproval,
                AllowedRoles: Transitions["log-sample-decision"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: ValidateSampleDecisionInput,
                ExecuteSideEffects: static (order, ctx) =>
                {
                    if (ctx.Decision == ClientDecision.ChangesRequested
                        && (ctx.SampleScope ?? SampleChangeScope.Sample) == SampleChangeScope.Sample
                        && ctx.TargetLineIds is { Count: > 0 })
                    {
                        var validProductionLineIds = order.Lines
                            .Where(l => l.Kind is OrderLineKind.Print or OrderLineKind.Garment)
                            .Select(l => l.Id)
                            .ToHashSet();

                        if (ctx.TargetLineIds.Any(id => !validProductionLineIds.Contains(id)))
                        {
                            return Result.Failure(new DomainError(
                                "VALIDATION_FAILED",
                                "One or more target lines are not valid production lines on this order."));
                        }
                    }

                    order.RecordSampleDecisionLog(
                        ctx.Decision!.Value,
                        ctx.ClientContact,
                        ctx.Notes,
                        ctx.EvidenceFileId,
                        ctx.UserId,
                        ctx.At);

                    if (ctx.Decision == ClientDecision.ChangesRequested)
                    {
                        var scope = ctx.SampleScope ?? SampleChangeScope.Sample;
                        if (scope == SampleChangeScope.Sample)
                        {
                            order.IncrementSampleRevisions();
                        }
                        else
                        {
                            order.IncrementDesignRevisions();
                            order.ClearApprovedProofs();
                        }
                    }

                    return Result.Success();
                },
                ComputeTarget: static (order, ctx) => ctx.Decision!.Value switch
                {
                    ClientDecision.Approved => (
                        OrderStatus.SampleApproved,
                        null,
                        string.IsNullOrWhiteSpace(ctx.Notes)
                            ? (string.IsNullOrWhiteSpace(ctx.ClientContact) ? null : ctx.ClientContact.Trim())
                            : ctx.Notes.Trim()),
                    ClientDecision.ChangesRequested when (ctx.SampleScope ?? SampleChangeScope.Sample) == SampleChangeScope.Sample => (
                        OrderStatus.SampleInProduction,
                        null,
                        ctx.Notes!.Trim()),
                    ClientDecision.ChangesRequested => (
                        OrderStatus.DesignInProgress,
                        null,
                        ctx.Notes!.Trim()),
                    ClientDecision.Rejected when ctx.RejectOutcome == DesignRejectOutcome.Hold => (
                        OrderStatus.OnHold,
                        order.Status,
                        ctx.Reason!.Trim()),
                    ClientDecision.Rejected when ctx.RejectOutcome == DesignRejectOutcome.Cancel => (
                        OrderStatus.Cancelled,
                        null,
                        ctx.Reason!.Trim()),
                    _ => throw new InvalidOperationException($"Unsupported decision '{ctx.Decision}'."),
                },
                EmitEvents: static (order, ctx) =>
                    ctx.Decision == ClientDecision.ChangesRequested
                    && (ctx.SampleScope ?? SampleChangeScope.Sample) == SampleChangeScope.Sample
                        ? BuildSampleTicketEvents(order, ctx.TargetLineIds, ctx.Notes)
                        : []),

            new ActiveRule(
                Action: "authorize-mass-production",
                CanApplyFrom: static order => order.Status == OrderStatus.SampleApproved,
                AllowedRoles: Transitions["authorize-mass-production"].AllowedRoles,
                EvaluateStateGuard: static (order, guard) =>
                {
                    if (order.MaterialStatus is not (MaterialStatus.Ready or MaterialStatus.External))
                    {
                        return new DomainError(
                            "ORDER_MATERIALS_NOT_READY",
                            "Materials must be ready or client-supplied before authorizing mass production.");
                    }

                    if (!guard.DepositSatisfied
                        && order.PaymentTerms is not (PaymentTerms.OnDelivery or PaymentTerms.Credit)
                        && order.DepositGate == DepositGate.BeforeProduction)
                    {
                        return new DomainError(
                            "ORDER_DEPOSIT_NOT_RECEIVED",
                            "Deposit payment must be received before authorizing mass production.");
                    }

                    return null;
                },
                EvaluateInputGuard: null,
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.MassProductionActive,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Reason) ? null : ctx.Reason.Trim()),
                EmitEvents: static (order, ctx) =>
                {
                    var events = new List<OrderDomainEvent>
                    {
                        new MassProductionAuthorizedEvent(order.Id, ctx.UserId, ctx.At),
                    };
                    events.AddRange(BuildMassTicketEvents(order));
                    return events;
                }),

            new ActiveRule(
                Action: "report-production-complete",
                CanApplyFrom: static order => order.Status == OrderStatus.MassProductionActive,
                AllowedRoles: Transitions["report-production-complete"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx =>
                {
                    if (ctx.Role == Role.PrintLead && ctx.TicketFloor == 6)
                    {
                        return new DomainError(
                            "AUTH_FORBIDDEN",
                            "Print floor lead cannot complete garment tickets.");
                    }

                    if (ctx.Role == Role.GarmentLead && ctx.TicketFloor == 2)
                    {
                        return new DomainError(
                            "AUTH_FORBIDDEN",
                            "Garment floor lead cannot complete print tickets.");
                    }

                    if (ctx.TicketGoodQty < ctx.TicketTargetQty)
                    {
                        if (ctx.Role != Role.SecondManager)
                        {
                            return new DomainError(
                                "ORDER_TARGET_NOT_REACHED",
                                "Good output quantity has not reached the ticket target.");
                        }

                        if (string.IsNullOrWhiteSpace(ctx.Reason))
                        {
                            return new DomainError(
                                "ORDER_REASON_REQUIRED",
                                "A reason is required to override completion below target.");
                        }
                    }

                    return null;
                },
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (
                    ctx.AllMassTicketsCompleted ? OrderStatus.ProductionCompleted : OrderStatus.MassProductionActive,
                    null,
                    !string.IsNullOrWhiteSpace(ctx.Reason)
                        ? ctx.Reason.Trim()
                        : (string.IsNullOrWhiteSpace(ctx.Notes) ? null : ctx.Notes.Trim())),
                EmitEvents: static (order, ctx) => ctx.AllMassTicketsCompleted
                    ? [new ProductionCompletedEvent(order.Id, ctx.UserId, ctx.At)]
                    : []),

            new ActiveRule(
                Action: "auto-ready-for-delivery",
                CanApplyFrom: static order =>
                    order.Status == OrderStatus.ProductionCompleted
                    && order.PaymentStatus is PaymentStatus.Paid or PaymentStatus.CreditAuthorized,
                AllowedRoles: Transitions["auto-ready-for-delivery"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: null,
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.ReadyForDelivery,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Notes) ? null : ctx.Notes.Trim()),
                IsSystemAction: true),

            new ActiveRule(
                Action: "record-delivery",
                CanApplyFrom: static order => order.Status == OrderStatus.ReadyForDelivery,
                AllowedRoles: Transitions["record-delivery"].AllowedRoles,
                EvaluateStateGuard: static (order, _) =>
                    order.PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.CreditAuthorized)
                        ? new DomainError(
                            "ORDER_DELIVERY_NOT_ALLOWED",
                            "Delivery is only allowed when the order is paid or credit-authorized.")
                        : null,
                EvaluateInputGuard: static ctx =>
                    string.IsNullOrWhiteSpace(ctx.ReceiverName) || string.IsNullOrWhiteSpace(ctx.ReceiverPhone)
                        ? new DomainError(
                            "ORDER_DELIVERY_DETAILS_REQUIRED",
                            "Receiver name and phone are required to record a delivery.")
                        : null,
                ExecuteSideEffects: static (order, ctx) =>
                    order.RecordDelivery(
                        ctx.DeliveryLines,
                        ctx.ReceiverName,
                        ctx.ReceiverPhone,
                        ctx.DeliveredAt ?? ctx.At,
                        ctx.DeliveryPhotoId,
                        ctx.Notes,
                        ctx.UserId,
                        ctx.At),
                ComputeTarget: static (order, ctx) => (
                    order.AreAllProductionLinesFullyDelivered()
                        ? OrderStatus.DeliveredAndClosed
                        : OrderStatus.ReadyForDelivery,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Notes) ? null : ctx.Notes.Trim())),

            new ActiveRule(
                Action: "close-order",
                CanApplyFrom: static order => order.Status == OrderStatus.ReadyForDelivery,
                AllowedRoles: Transitions["close-order"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx => string.IsNullOrWhiteSpace(ctx.Reason)
                    ? new DomainError("ORDER_REASON_REQUIRED", "A reason is required to close an order early.")
                    : null,
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (
                    OrderStatus.DeliveredAndClosed,
                    null,
                    ctx.Reason!.Trim())),

            new ActiveRule(
                Action: "hold",
                CanApplyFrom: static order => order.Status is not (
                    OrderStatus.OnHold or OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled),
                AllowedRoles: Transitions["hold"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx => string.IsNullOrWhiteSpace(ctx.Reason)
                    ? new DomainError("ORDER_REASON_REQUIRED", "A reason is required to place an order on hold.")
                    : null,
                ExecuteSideEffects: null,
                ComputeTarget: static (order, ctx) => (OrderStatus.OnHold, order.Status, ctx.Reason!.Trim())),

            new ActiveRule(
                Action: "resume",
                CanApplyFrom: static order => order.Status == OrderStatus.OnHold && order.PreviousStatus is not null,
                AllowedRoles: Transitions["resume"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: null,
                ExecuteSideEffects: null,
                ComputeTarget: static (order, ctx) => (
                    order.PreviousStatus!.Value,
                    null,
                    string.IsNullOrWhiteSpace(ctx.Reason) ? null : ctx.Reason.Trim())),

            new ActiveRule(
                Action: "cancel",
                CanApplyFrom: static order => order.Status is not (
                    OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled),
                AllowedRoles: Transitions["cancel"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx => string.IsNullOrWhiteSpace(ctx.Reason)
                    ? new DomainError("ORDER_REASON_REQUIRED", "A reason is required to cancel an order.")
                    : null,
                ExecuteSideEffects: null,
                ComputeTarget: static (_, ctx) => (OrderStatus.Cancelled, null, ctx.Reason!.Trim())),
        ];

    private static List<OrderDomainEvent> BuildSampleTicketEvents(
        Order order,
        IReadOnlyList<Guid>? targetLineIds,
        string? notes)
    {
        var filterSet = targetLineIds is { Count: > 0 }
            ? targetLineIds.Where(id => id != Guid.Empty).ToHashSet()
            : null;
        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        var events = new List<OrderDomainEvent>();
        foreach (var line in order.Lines)
        {
            if (line.Kind is not (OrderLineKind.Print or OrderLineKind.Garment))
            {
                continue;
            }

            if (filterSet is not null && !filterSet.Contains(line.Id))
            {
                continue;
            }

            var floor = line.Kind == OrderLineKind.Print ? 2 : 6;
            events.Add(new SampleTicketCreatedEvent(order.Id, line.Id, floor, normalizedNotes));
        }

        return events;
    }

    private static List<OrderDomainEvent> BuildMassTicketEvents(Order order)
    {
        var events = new List<OrderDomainEvent>();
        foreach (var line in order.Lines)
        {
            if (line.Kind is not (OrderLineKind.Print or OrderLineKind.Garment))
            {
                continue;
            }

            var floor = line.Kind == OrderLineKind.Print ? 2 : 6;
            events.Add(new MassTicketCreatedEvent(order.Id, line.Id, floor, line.Quantity));
        }

        return events;
    }

    private static DomainError? ValidateSampleDecisionInput(OrderActionContext ctx)
    {
        if (ctx.Decision is null)
        {
            return new DomainError("VALIDATION_FAILED", "Client decision is required.");
        }

        return ctx.Decision.Value switch
        {
            ClientDecision.Approved => null,
            ClientDecision.ChangesRequested => string.IsNullOrWhiteSpace(ctx.Notes)
                ? new DomainError("ORDER_NOTES_REQUIRED", "Notes are required when requesting sample changes.")
                : null,
            ClientDecision.Rejected => ValidateRejectedDecision(ctx),
            _ => new DomainError("VALIDATION_FAILED", "Unsupported client decision."),
        };
    }

    private static DomainError? ValidateDesignDecisionInput(OrderActionContext ctx)
    {
        if (ctx.Decision is null)
        {
            return new DomainError("VALIDATION_FAILED", "Client decision is required.");
        }

        return ctx.Decision.Value switch
        {
            ClientDecision.Approved => null,
            ClientDecision.ChangesRequested => string.IsNullOrWhiteSpace(ctx.Notes)
                ? new DomainError("ORDER_NOTES_REQUIRED", "Notes are required when requesting design changes.")
                : null,
            ClientDecision.Rejected => ValidateRejectedDecision(ctx),
            _ => new DomainError("VALIDATION_FAILED", "Unsupported client decision."),
        };
    }

    private static DomainError? ValidateRejectedDecision(OrderActionContext ctx)
    {
        if (ctx.RejectOutcome is null)
        {
            return new DomainError("VALIDATION_FAILED", "Reject outcome is required when design is rejected.");
        }

        if (ctx.RejectOutcome == DesignRejectOutcome.Cancel && ctx.Role != Role.SecondManager)
        {
            return new DomainError("AUTH_FORBIDDEN", "Only the Second Manager can cancel a rejected order.");
        }

        if (string.IsNullOrWhiteSpace(ctx.Reason))
        {
            return new DomainError("ORDER_REASON_REQUIRED", "A reason is required when rejecting a design.");
        }

        return null;
    }

    private static Dictionary<string, OrderTransitionMetadata> BuildTransitions() =>
        new(StringComparer.Ordinal)
        {
            ["create"] = new(
                "create",
                null,
                OrderStatus.PendingReview,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["start-design"] = new(
                "start-design",
                OrderStatus.PendingReview,
                OrderStatus.DesignInProgress,
                Roles(Role.SecondManager),
                IsSystemAction: false),

            ["upload-proof"] = new(
                "upload-proof",
                OrderStatus.DesignInProgress,
                OrderStatus.ProofUploaded,
                Roles(Role.Designer, Role.SecondManager),
                IsSystemAction: false),

            ["mark-proof-shared"] = new(
                "mark-proof-shared",
                OrderStatus.ProofUploaded,
                OrderStatus.AwaitingDesignApproval,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["log-design-decision"] = new(
                "log-design-decision",
                OrderStatus.AwaitingDesignApproval,
                OrderStatus.DesignApproved,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["auto-start-sample"] = new(
                "auto-start-sample",
                OrderStatus.DesignApproved,
                OrderStatus.SampleInProduction,
                Roles(),
                IsSystemAction: true),

            ["skip-sample"] = new(
                "skip-sample",
                OrderStatus.DesignApproved,
                OrderStatus.SampleApproved,
                Roles(Role.SecondManager),
                IsSystemAction: false),

            ["mark-sample-ready"] = new(
                "mark-sample-ready",
                OrderStatus.SampleInProduction,
                OrderStatus.SampleReady,
                Roles(
                    Role.SecondManager,
                    Role.PrintLead,
                    Role.PrintOperator,
                    Role.GarmentLead,
                    Role.GarmentOperator),
                IsSystemAction: false),

            ["mark-sample-presented"] = new(
                "mark-sample-presented",
                OrderStatus.SampleReady,
                OrderStatus.AwaitingSampleApproval,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["log-sample-decision"] = new(
                "log-sample-decision",
                OrderStatus.AwaitingSampleApproval,
                OrderStatus.SampleApproved,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["authorize-mass-production"] = new(
                "authorize-mass-production",
                OrderStatus.SampleApproved,
                OrderStatus.MassProductionActive,
                Roles(Role.SecondManager),
                IsSystemAction: false),

            ["report-production-complete"] = new(
                "report-production-complete",
                OrderStatus.MassProductionActive,
                OrderStatus.ProductionCompleted,
                Roles(Role.SecondManager, Role.PrintLead, Role.GarmentLead),
                IsSystemAction: false),

            ["auto-ready-for-delivery"] = new(
                "auto-ready-for-delivery",
                OrderStatus.ProductionCompleted,
                OrderStatus.ReadyForDelivery,
                Roles(),
                IsSystemAction: true),

            ["record-delivery"] = new(
                "record-delivery",
                OrderStatus.ReadyForDelivery,
                OrderStatus.DeliveredAndClosed,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["close-order"] = new(
                "close-order",
                OrderStatus.ReadyForDelivery,
                OrderStatus.DeliveredAndClosed,
                Roles(Role.SecondManager),
                IsSystemAction: false),

            ["hold"] = new(
                "hold",
                null,
                OrderStatus.OnHold,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["resume"] = new(
                "resume",
                OrderStatus.OnHold,
                null,
                Roles(Role.FirstManager, Role.SecondManager),
                IsSystemAction: false),

            ["cancel"] = new(
                "cancel",
                null,
                OrderStatus.Cancelled,
                Roles(Role.SecondManager),
                IsSystemAction: false),
        };

    private static IReadOnlySet<Role> Roles(params Role[] roles) => new HashSet<Role>(roles);
}
