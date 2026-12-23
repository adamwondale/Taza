using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Billing;
using Taza.Domain.Billing;
using Taza.Domain.Common;

namespace Taza.Api.Endpoints;

internal static class BillingEndpoints
{
    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var orders = endpoints.MapGroup("/api/orders/{id:guid}").RequireAuthorization();

        orders.MapGet("/billing", async (
            Guid id,
            GetOrderBillingHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetOrderBillingQuery(id), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PricesView);

        orders.MapGet("/payments", async (
            Guid id,
            GetOrderBillingHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new GetOrderBillingQuery(id), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value.Payments)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PricesView);

        orders.MapPost("/invoices", async (
            Guid id,
            CreateInvoiceRequest request,
            CreateInvoiceHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new CreateInvoiceCommand(
                id,
                request.Type,
                request.Amount,
                request.VatAmount,
                request.WithholdingAmount,
                request.FiscalReceiptNo), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.InvoicesCreate);

        orders.MapPost("/payments", async (
            Guid id,
            RecordPaymentRequest request,
            RecordPaymentHandler handler,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new RecordPaymentCommand(
                id,
                request.Amount,
                request.Method,
                request.Reference,
                request.BankName,
                request.ChequeNo,
                request.ReceivedAt ?? timeProvider.GetUtcNow(),
                request.AttachmentId), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PaymentsRecord);

        orders.MapPost("/credit", async (
            Guid id,
            AuthorizeCreditRequest request,
            AuthorizeCreditHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new AuthorizeCreditCommand(
                id,
                request.Amount,
                request.DueDate,
                request.Note), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.OrdersAuthorizeCredit);

        orders.MapPost("/refund-decision", async (
            Guid id,
            RefundDecisionRequest request,
            RecordRefundDecisionHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new RecordRefundDecisionCommand(
                id,
                request.Decision,
                request.Reason,
                request.RefundPaymentId), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PaymentsRecord);

        var payments = endpoints.MapGroup("/api/payments/{id:guid}").RequireAuthorization();

        var immutableError = new DomainError("PAYMENT_IMMUTABLE", "Payments cannot be edited or deleted. Record a reversal instead.");
        payments.MapMethods("", ["PUT", "PATCH", "DELETE"], () => ProblemDetailsMapper.ToResult(immutableError));

        payments.MapPost("/reverse", async (
            Guid id,
            ReversePaymentRequest request,
            ReversePaymentHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new ReversePaymentCommand(id, request.Reason), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PaymentsReverse);

        payments.MapPost("/cheque-events", async (
            Guid id,
            AddChequeEventRequest request,
            AddChequeEventHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new AddChequeEventCommand(id, request.Status, request.Reason), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PaymentsRecord);

        endpoints.MapGet("/api/receivables", async (
            ListReceivablesHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(new ListReceivablesQuery(), ct);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : ProblemDetailsMapper.ToResult(result.Error!);
        }).RequireAuthorization(Permissions.PricesView);

        return endpoints;
    }

    private sealed record CreateInvoiceRequest(
        InvoiceType Type,
        decimal Amount,
        string FiscalReceiptNo,
        decimal VatAmount = 0m,
        decimal WithholdingAmount = 0m);

    private sealed record RecordPaymentRequest(
        decimal Amount,
        PaymentMethod Method,
        string Reference,
        string? BankName = null,
        string? ChequeNo = null,
        DateTimeOffset? ReceivedAt = null,
        Guid? AttachmentId = null);

    private sealed record ReversePaymentRequest(
        string? Reason = null);

    private sealed record AddChequeEventRequest(
        ChequeStatus Status,
        string? Reason = null);

    private sealed record AuthorizeCreditRequest(
        decimal Amount,
        DateOnly DueDate,
        string? Note = null);

    private sealed record RefundDecisionRequest(
        RefundDecisionType Decision,
        string? Reason = null,
        Guid? RefundPaymentId = null);
}
