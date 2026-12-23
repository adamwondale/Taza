using Taza.Domain.Billing;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Billing;

public sealed record ClientBalanceSummary(
    decimal TotalBilled,
    decimal TotalPaid,
    decimal Outstanding,
    decimal CreditExposure);

public sealed record ReceivableRecord(
    Guid OrderId,
    string OrderNo,
    Guid ClientId,
    string ClientName,
    OrderStatus OrderStatus,
    PaymentStatus PaymentStatus,
    decimal CreditAmount,
    decimal Balance,
    DateOnly DueDate,
    bool IsOverdue);

public interface IBillingRepository
{
    Task<IReadOnlyList<Invoice>> GetInvoicesByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> GetPaymentsByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<Payment?> GetPaymentByIdAsync(Guid paymentId, CancellationToken cancellationToken = default);

    Task<CreditAuthorization?> GetCreditByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<RefundDecision?> GetRefundDecisionByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<decimal> GetPaidAmountByOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default);

    Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default);

    Task AddChequeEventAsync(ChequeEvent chequeEvent, CancellationToken cancellationToken = default);

    Task AddCreditAsync(CreditAuthorization credit, CancellationToken cancellationToken = default);

    Task AddRefundDecisionAsync(RefundDecision decision, CancellationToken cancellationToken = default);

    Task<decimal> GetClientCreditExposureAsync(
        Guid clientId,
        Guid? excludeOrderId = null,
        CancellationToken cancellationToken = default);

    Task<ClientBalanceSummary> GetClientBalanceSummaryAsync(
        Guid clientId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReceivableRecord>> ListReceivablesAsync(
        DateOnly today,
        CancellationToken cancellationToken = default);
}
