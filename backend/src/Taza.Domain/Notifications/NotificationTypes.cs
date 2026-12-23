using Taza.Domain.Common;

namespace Taza.Domain.Notifications;

public static class NotificationTypes
{
    public const string OrderCreated = "order_created";
    public const string DesignerAssigned = "designer_assigned";
    public const string DesignChangesRequested = "design_changes_requested";
    public const string ProofUploaded = "proof_uploaded";
    public const string ClientDecisionLogged = "client_decision_logged";
    public const string TicketCreated = "ticket_created";
    public const string TicketAssigned = "ticket_assigned";
    public const string SampleReady = "sample_ready";
    public const string SampleApproved = "sample_approved";
    public const string ProductionCompleted = "production_completed";
    public const string ReadyForDelivery = "ready_for_delivery";
    public const string StockLow = "stock.low";
    public const string StockOut = "stock.out";
    public const string StockRecovered = "stock.recovered";
    public const string MaterialShortage = "material_shortage";
    public const string DamageRequestPending = "damage_request_pending";
    public const string DeadlineInTwoDays = "deadline_in_two_days";
    public const string DeadlinePassed = "deadline_passed";
    public const string ClientDecisionPending = "client_decision_pending";
    public const string PaymentReceived = "payment_received";
    public const string ChequeBounced = "cheque_bounced";
    public const string CreditOverdue = "credit_overdue";

    public static IReadOnlyList<string> AllTypes { get; } =
    [
        OrderCreated,
        DesignerAssigned,
        DesignChangesRequested,
        ProofUploaded,
        ClientDecisionLogged,
        TicketCreated,
        TicketAssigned,
        SampleReady,
        SampleApproved,
        ProductionCompleted,
        ReadyForDelivery,
        StockLow,
        StockOut,
        StockRecovered,
        MaterialShortage,
        DamageRequestPending,
        DeadlineInTwoDays,
        DeadlinePassed,
        ClientDecisionPending,
        PaymentReceived,
        ChequeBounced,
        CreditOverdue,
    ];

    private static readonly HashSet<string> AllTypesSet = new(AllTypes, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlySet<string> CriticalTypes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        DesignerAssigned,
        TicketAssigned,
        TicketCreated,
        ClientDecisionLogged,
        DesignChangesRequested,
        SampleApproved,
        ProductionCompleted,
        StockOut,
    };

    public static IReadOnlyList<string> MutableTypes { get; } =
        AllTypes.Where(t => !CriticalTypes.Contains(t)).ToArray();

    public static string NormalizeType(string eventType) =>
        string.IsNullOrWhiteSpace(eventType)
            ? string.Empty
            : eventType.Trim().ToLowerInvariant();

    public static bool IsCritical(string eventType) =>
        CriticalTypes.Contains(NormalizeType(eventType));

    public static bool ShouldDeliver(string eventType, IReadOnlyCollection<string>? mutedTypes)
    {
        var normalized = NormalizeType(eventType);
        if (CriticalTypes.Contains(normalized))
        {
            return true;
        }

        if (mutedTypes is null || mutedTypes.Count == 0)
        {
            return true;
        }

        foreach (var muted in mutedTypes)
        {
            if (string.Equals(NormalizeType(muted), normalized, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public static Result<IReadOnlyList<string>> ValidateMutedTypes(IReadOnlyCollection<string>? requested)
    {
        if (requested is null || requested.Count == 0)
        {
            return Result.Success<IReadOnlyList<string>>([]);
        }

        var normalizedList = new List<string>(requested.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in requested)
        {
            var normalized = NormalizeType(raw);
            if (!AllTypesSet.Contains(normalized))
            {
                return Result.Failure<IReadOnlyList<string>>(
                    new DomainError("VALIDATION_FAILED", $"Unknown notification type '{raw}'."));
            }

            if (CriticalTypes.Contains(normalized))
            {
                return Result.Failure<IReadOnlyList<string>>(
                    new DomainError("VALIDATION_FAILED", $"Critical notification type '{normalized}' cannot be muted."));
            }

            if (seen.Add(normalized))
            {
                normalizedList.Add(normalized);
            }
        }

        return Result.Success<IReadOnlyList<string>>(normalizedList);
    }
}
