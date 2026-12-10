using Taza.Domain.Users;

namespace Taza.Domain.Orders;

/// <summary>
/// Static, data-driven order transition metadata from docs/02-backend-guide.md §5.
/// P01 only declares the action-to-role table so <c>PermissionMatrix</c> can be proven
/// consistent; guards and <c>Order.Apply</c> arrive with P03.
/// </summary>
public static class OrderStateMachine
{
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
