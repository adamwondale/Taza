using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Domain.Orders;

namespace Taza.Application.Tests.Common.Auth;

[Trait("Phase", "P01")]
public sealed class OrderStateMachineConsistencyTests
{
    private static readonly IReadOnlyDictionary<string, string> ActionPermissions =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["create"] = Permissions.OrdersCreate,
            ["start-design"] = Permissions.OrdersStartDesign,
            ["upload-proof"] = Permissions.OrdersUploadProof,
            ["mark-proof-shared"] = Permissions.OrdersLogDecision,
            ["log-design-decision"] = Permissions.OrdersLogDecision,
            ["skip-sample"] = Permissions.OrdersSkipSample,
            ["mark-sample-ready"] = Permissions.TicketsUpdateOwn,
            ["mark-sample-presented"] = Permissions.OrdersLogDecision,
            ["log-sample-decision"] = Permissions.OrdersLogDecision,
            ["authorize-mass-production"] = Permissions.OrdersAuthorizeProduction,
            ["report-production-complete"] = Permissions.TicketsComplete,
            ["record-delivery"] = Permissions.OrdersDeliver,
            ["close-order"] = Permissions.OrdersClose,
            ["hold"] = Permissions.OrdersHold,
            ["resume"] = Permissions.OrdersHold,
            ["cancel"] = Permissions.OrdersCancel,
        };

    private static readonly string[] SystemActions =
    [
        "auto-start-sample",
        "auto-ready-for-delivery",
    ];

    [Fact]
    public void NonSystemActions_MatchPermissionMatrixRoles()
    {
        var mismatches = new List<string>();

        foreach (var (action, permission) in ActionPermissions)
        {
            OrderStateMachine.Transitions.ShouldContainKey(action);

            var transition = OrderStateMachine.Transitions[action];
            transition.IsSystemAction.ShouldBeFalse($"{action} must not be a system action");

            var expected = PermissionMatrix.RolesWith(permission);
            if (!transition.AllowedRoles.SetEquals(expected))
            {
                mismatches.Add(
                    $"{action}: transition has [{string.Join(", ", transition.AllowedRoles)}] "
                    + $"but {permission} grants [{string.Join(", ", expected)}]");
            }
        }

        mismatches.ShouldBeEmpty();
    }

    [Fact]
    public void SystemActions_HaveNoAllowedRoles()
    {
        foreach (var action in SystemActions)
        {
            OrderStateMachine.Transitions.ShouldContainKey(action);

            var transition = OrderStateMachine.Transitions[action];
            transition.IsSystemAction.ShouldBeTrue($"{action} must be a system action");
            transition.AllowedRoles.ShouldBeEmpty();
        }
    }

    [Fact]
    public void EveryTransition_IsMappedToAPermissionOrIsSystem()
    {
        foreach (var (action, transition) in OrderStateMachine.Transitions)
        {
            (ActionPermissions.ContainsKey(action) || transition.IsSystemAction)
                .ShouldBeTrue($"{action} needs a permission mapping or must be a system action");
        }
    }
}
