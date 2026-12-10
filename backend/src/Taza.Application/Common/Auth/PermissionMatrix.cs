using Taza.Domain.Users;

namespace Taza.Application.Common.Auth;

public static class PermissionMatrix
{
    private static readonly IReadOnlySet<string> Empty = new HashSet<string>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<Role, IReadOnlySet<string>> Matrix =
        new Dictionary<Role, IReadOnlySet<string>>
        {
            [Role.FirstManager] = Set(
                Permissions.ClientsView,
                Permissions.ClientsManage,
                Permissions.ItemsView,
                Permissions.OrdersView,
                Permissions.OrdersCreate,
                Permissions.OrdersReceiveClientMaterial,
                Permissions.OrdersLogDecision,
                Permissions.OrdersDeliver,
                Permissions.OrdersHold,
                Permissions.StockView,
                Permissions.PricesView,
                Permissions.ReportsOperational,
                Permissions.ReportsFinance,
                Permissions.ReportsStockOwn),

            [Role.SecondManager] = new HashSet<string>(Permissions.All, StringComparer.Ordinal),

            [Role.Designer] = Set(
                Permissions.OrdersView,
                Permissions.OrdersUploadProof),

            [Role.Accountant] = Set(
                Permissions.ClientsView,
                Permissions.ClientsManage,
                Permissions.ItemsView,
                Permissions.OrdersView,
                Permissions.InvoicesCreate,
                Permissions.PaymentsRecord,
                Permissions.PaymentsReverse,
                Permissions.PricesView,
                Permissions.ReportsFinance),

            [Role.PrintLead] = Set(
                Permissions.ItemsView,
                Permissions.OrdersReceiveClientMaterial,
                Permissions.TicketsViewOwn,
                Permissions.TicketsAssign,
                Permissions.TicketsUpdateOwn,
                Permissions.TicketsReportOutput,
                Permissions.TicketsComplete,
                Permissions.StockView,
                Permissions.StockManageOwn,
                Permissions.StockRequestDamage,
                Permissions.ReportsStockOwn),

            [Role.PrintOperator] = Set(
                Permissions.TicketsViewOwn,
                Permissions.TicketsUpdateOwn,
                Permissions.TicketsReportOutput),

            [Role.GarmentLead] = Set(
                Permissions.ItemsView,
                Permissions.OrdersReceiveClientMaterial,
                Permissions.TicketsViewOwn,
                Permissions.TicketsAssign,
                Permissions.TicketsUpdateOwn,
                Permissions.TicketsReportOutput,
                Permissions.TicketsComplete,
                Permissions.StockView,
                Permissions.StockManageOwn,
                Permissions.StockRequestDamage,
                Permissions.ReportsStockOwn),

            [Role.GarmentOperator] = Set(
                Permissions.TicketsViewOwn,
                Permissions.TicketsUpdateOwn,
                Permissions.TicketsReportOutput),

            [Role.SystemAdmin] = Set(Permissions.UsersManage),
        };

    public static IReadOnlySet<string> For(Role role) =>
        Matrix.TryGetValue(role, out var permissions) ? permissions : Empty;

    public static bool HasPermission(Role role, string permission) => For(role).Contains(permission);

    public static IReadOnlySet<Role> RolesWith(string permission) =>
        Matrix
            .Where(pair => pair.Value.Contains(permission))
            .Select(pair => pair.Key)
            .ToHashSet();

    private static IReadOnlySet<string> Set(params string[] permissions) =>
        new HashSet<string>(permissions, StringComparer.Ordinal);
}
