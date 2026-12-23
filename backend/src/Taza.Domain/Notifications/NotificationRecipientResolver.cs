using Taza.Domain.Users;

namespace Taza.Domain.Notifications;

public enum NotificationGateType
{
    Design,
    Sample,
}

public sealed record RecipientCandidate(Guid UserId, Role Role, int? Floor, bool IsActive);

public sealed record RecipientContext(
    Guid? AssignedDesignerId = null,
    int? OrderFloor = null,
    int? TicketFloor = null,
    IReadOnlyCollection<Guid>? AssignedWorkerIds = null,
    int? LocationFloor = null,
    Guid? CurrentAssigneeId = null,
    NotificationGateType? GateType = null,
    DayOfWeek? DayOfWeekInEat = null);

public static class NotificationRecipientResolver
{
    public static IReadOnlyList<Guid> Resolve(
        string eventType,
        IReadOnlyList<RecipientCandidate> candidates,
        RecipientContext context)
    {
        var active = candidates.Where(c => c.IsActive).ToList();
        var activeIds = active.Select(c => c.UserId).ToHashSet();
        var results = new List<Guid>();

        void AddByRoles(params Role[] roles)
        {
            foreach (var candidate in active)
            {
                if (roles.Contains(candidate.Role))
                {
                    results.Add(candidate.UserId);
                }
            }
        }

        void AddFloorLead(int? floor)
        {
            if (floor is not { } targetFloor)
            {
                return;
            }

            foreach (var candidate in active)
            {
                if (FloorLeadMatchesFloor(candidate.Role, candidate.Floor, targetFloor))
                {
                    results.Add(candidate.UserId);
                }
            }
        }

        void AddIfActive(Guid? userId)
        {
            if (userId is { } id && activeIds.Contains(id))
            {
                results.Add(id);
            }
        }

        switch (NotificationTypes.NormalizeType(eventType))
        {
            case NotificationTypes.OrderCreated:
            case NotificationTypes.SampleApproved:
            case NotificationTypes.DamageRequestPending:
                AddByRoles(Role.SecondManager);
                break;

            case NotificationTypes.DesignerAssigned:
            case NotificationTypes.DesignChangesRequested:
                AddIfActive(context.AssignedDesignerId);
                break;

            case NotificationTypes.ProofUploaded:
            case NotificationTypes.SampleReady:
                AddByRoles(Role.FirstManager, Role.SecondManager);
                break;

            case NotificationTypes.ClientDecisionLogged:
                AddByRoles(Role.SecondManager);
                if (context.GateType == NotificationGateType.Design)
                {
                    AddIfActive(context.AssignedDesignerId);
                }
                else if (context.GateType == NotificationGateType.Sample)
                {
                    AddFloorLead(context.OrderFloor);
                }
                break;

            case NotificationTypes.TicketCreated:
            case NotificationTypes.TicketAssigned:
                AddFloorLead(context.TicketFloor ?? context.OrderFloor);
                if (context.AssignedWorkerIds is { Count: > 0 } workers)
                {
                    foreach (var workerId in workers)
                    {
                        AddIfActive(workerId);
                    }
                }
                break;

            case NotificationTypes.ProductionCompleted:
                AddByRoles(Role.SecondManager, Role.FirstManager, Role.Accountant);
                break;

            case NotificationTypes.ReadyForDelivery:
            case NotificationTypes.ClientDecisionPending:
                AddByRoles(Role.FirstManager);
                break;

            case NotificationTypes.StockLow:
            case NotificationTypes.StockOut:
            case NotificationTypes.StockRecovered:
            case NotificationTypes.MaterialShortage:
                AddByRoles(Role.SecondManager, Role.FirstManager);
                AddFloorLead(context.LocationFloor ?? context.OrderFloor);
                break;

            case NotificationTypes.DeadlineInTwoDays:
            case NotificationTypes.DeadlinePassed:
                AddByRoles(Role.FirstManager, Role.SecondManager);
                AddIfActive(context.CurrentAssigneeId);
                break;

            case NotificationTypes.PaymentReceived:
            case NotificationTypes.ChequeBounced:
                AddByRoles(Role.Accountant, Role.SecondManager);
                break;

            case NotificationTypes.CreditOverdue:
                AddByRoles(Role.Accountant);
                if (context.DayOfWeekInEat == DayOfWeek.Monday)
                {
                    AddByRoles(Role.SecondManager);
                }
                break;
        }

        return results.Distinct().ToArray();
    }

    private static bool FloorLeadMatchesFloor(Role role, int? candidateFloor, int targetFloor) =>
        targetFloor switch
        {
            2 => role == Role.PrintLead && (candidateFloor is null || candidateFloor == 2),
            6 => role == Role.GarmentLead && (candidateFloor is null || candidateFloor == 6),
            _ => (role is Role.PrintLead or Role.GarmentLead) && candidateFloor == targetFloor,
        };
}
