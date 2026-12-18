using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Domain.Orders;

public sealed record OrderActionContext(
    Role Role,
    Guid UserId,
    DateTimeOffset At,
    string? Reason = null);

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

/// <summary>
/// Static, data-driven order transition metadata from docs/02-backend-guide.md §5.
/// P01 declares the full 18-transition action-to-role table; P03 activates runtime
/// <c>Apply</c> and <c>Actions</c> for <c>hold</c>, <c>resume</c>, and <c>cancel</c>.
/// </summary>
public static class OrderStateMachine
{
    private sealed record ActiveRule(
        string Action,
        Func<Order, bool> CanApplyFrom,
        IReadOnlySet<Role> AllowedRoles,
        Func<Order, DomainError?>? EvaluateStateGuard,
        Func<OrderActionContext, DomainError?>? EvaluateInputGuard,
        Func<Order, OrderActionContext, (OrderStatus ToStatus, OrderStatus? PreviousStatus, string? Note)> ComputeTarget);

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

        if (!rule.AllowedRoles.Contains(context.Role))
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(new DomainError(
                "AUTH_FORBIDDEN",
                $"Role '{context.Role}' is not permitted to execute '{action}'."));
        }

        var stateGuardError = rule.EvaluateStateGuard?.Invoke(order);
        if (stateGuardError is not null)
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(stateGuardError);
        }

        var inputGuardError = rule.EvaluateInputGuard?.Invoke(context);
        if (inputGuardError is not null)
        {
            return Result.Failure<IReadOnlyList<OrderDomainEvent>>(inputGuardError);
        }

        var (toStatus, previousStatus, note) = rule.ComputeTarget(order, context);
        var fromStatus = order.TransitionTo(
            toStatus,
            previousStatus,
            rule.Action,
            context.UserId,
            note,
            context.At);

        IReadOnlyList<OrderDomainEvent> events =
        [
            new OrderStatusChangedEvent(
                order.Id,
                fromStatus,
                toStatus,
                rule.Action,
                context.UserId,
                context.At),
        ];

        return Result.Success(events);
    }

    public static OrderActionsResult Actions(Order order, Role role)
    {
        var allowed = new List<string>();
        var blocked = new List<BlockedAction>();

        foreach (var rule in ActiveRules)
        {
            if (!rule.CanApplyFrom(order) || !rule.AllowedRoles.Contains(role))
            {
                continue;
            }

            var stateGuardError = rule.EvaluateStateGuard?.Invoke(order);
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
                Action: "hold",
                CanApplyFrom: static order => order.Status is not (
                    OrderStatus.OnHold or OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled),
                AllowedRoles: Transitions["hold"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: static ctx => string.IsNullOrWhiteSpace(ctx.Reason)
                    ? new DomainError("ORDER_REASON_REQUIRED", "A reason is required to place an order on hold.")
                    : null,
                ComputeTarget: static (order, ctx) => (OrderStatus.OnHold, order.Status, ctx.Reason!.Trim())),

            new ActiveRule(
                Action: "resume",
                CanApplyFrom: static order => order.Status == OrderStatus.OnHold && order.PreviousStatus is not null,
                AllowedRoles: Transitions["resume"].AllowedRoles,
                EvaluateStateGuard: null,
                EvaluateInputGuard: null,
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
                ComputeTarget: static (_, ctx) => (OrderStatus.Cancelled, null, ctx.Reason!.Trim())),
        ];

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
