namespace Taza.Application.Common.Auth;

public static class Permissions
{
    public const string ClientsView = "clients.view";
    public const string ClientsManage = "clients.manage";
    public const string ItemsView = "items.view";
    public const string ItemsManage = "items.manage";
    public const string SuppliersManage = "suppliers.manage";
    public const string OrdersView = "orders.view";
    public const string OrdersCreate = "orders.create";
    public const string OrdersStartDesign = "orders.start-design";
    public const string OrdersDefineMaterials = "orders.define-materials";
    public const string OrdersReceiveClientMaterial = "orders.receive-client-material";
    public const string OrdersUploadProof = "orders.upload-proof";
    public const string OrdersLogDecision = "orders.log-decision";
    public const string OrdersSkipSample = "orders.skip-sample";
    public const string OrdersAuthorizeProduction = "orders.authorize-production";
    public const string OrdersDeliver = "orders.deliver";
    public const string OrdersClose = "orders.close";
    public const string OrdersHold = "orders.hold";
    public const string OrdersCancel = "orders.cancel";
    public const string TicketsViewOwn = "tickets.view-own";
    public const string TicketsAssign = "tickets.assign";
    public const string TicketsUpdateOwn = "tickets.update-own";
    public const string TicketsReportOutput = "tickets.report-output";
    public const string TicketsComplete = "tickets.complete";
    public const string StockView = "stock.view";
    public const string StockManageOwn = "stock.manage-own";
    public const string StockRequestDamage = "stock.request-damage";
    public const string StockApproveDamage = "stock.approve-damage";
    public const string StockCount = "stock.count";
    public const string InvoicesCreate = "invoices.create";
    public const string PaymentsRecord = "payments.record";
    public const string PaymentsReverse = "payments.reverse";
    public const string OrdersAuthorizeCredit = "orders.authorize-credit";
    public const string PricesView = "prices.view";
    public const string ReportsOperational = "reports.operational";
    public const string ReportsFinance = "reports.finance";
    public const string ReportsStockOwn = "reports.stock-own";
    public const string AuditView = "audit.view";
    public const string UsersManage = "users.manage";

    public static IReadOnlyList<string> All { get; } =
    [
        ClientsView,
        ClientsManage,
        ItemsView,
        ItemsManage,
        SuppliersManage,
        OrdersView,
        OrdersCreate,
        OrdersStartDesign,
        OrdersDefineMaterials,
        OrdersReceiveClientMaterial,
        OrdersUploadProof,
        OrdersLogDecision,
        OrdersSkipSample,
        OrdersAuthorizeProduction,
        OrdersDeliver,
        OrdersClose,
        OrdersHold,
        OrdersCancel,
        TicketsViewOwn,
        TicketsAssign,
        TicketsUpdateOwn,
        TicketsReportOutput,
        TicketsComplete,
        StockView,
        StockManageOwn,
        StockRequestDamage,
        StockApproveDamage,
        StockCount,
        InvoicesCreate,
        PaymentsRecord,
        PaymentsReverse,
        OrdersAuthorizeCredit,
        PricesView,
        ReportsOperational,
        ReportsFinance,
        ReportsStockOwn,
        AuditView,
        UsersManage,
    ];
}
