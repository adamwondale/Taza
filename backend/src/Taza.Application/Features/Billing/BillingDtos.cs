using Taza.Application.Common.Auth;
using Taza.Domain.Billing;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Billing;

public sealed record InvoiceDto(
    Guid Id,
    Guid OrderId,
    InvoiceType Type,
    [property: PriceField] decimal Amount,
    [property: PriceField] decimal VatAmount,
    [property: PriceField] decimal WithholdingAmount,
    string FiscalReceiptNo,
    Guid CreatedByUserId,
    string CreatedByName,
    DateTimeOffset CreatedAt);

public sealed record ChequeEventDto(
    Guid Id,
    Guid PaymentId,
    ChequeStatus Status,
    string? Reason,
    Guid RecordedByUserId,
    string RecordedByName,
    DateTimeOffset RecordedAt);

public sealed record PaymentDto(
    Guid Id,
    Guid OrderId,
    [property: PriceField] decimal Amount,
    PaymentMethod Method,
    string Reference,
    string? BankName,
    string? ChequeNo,
    DateTimeOffset ReceivedAt,
    Guid? AttachmentId,
    Guid? ReversalOfPaymentId,
    string? Reason,
    Guid RecordedByUserId,
    string RecordedByName,
    DateTimeOffset CreatedAt,
    ChequeStatus? CurrentChequeStatus,
    IReadOnlyList<ChequeEventDto> ChequeEvents);

public sealed record CreditAuthorizationDto(
    Guid Id,
    Guid OrderId,
    [property: PriceField] decimal Amount,
    DateOnly DueDate,
    string? Note,
    Guid AuthorizedByUserId,
    string AuthorizedByName,
    DateTimeOffset AuthorizedAt);

public sealed record RefundDecisionDto(
    Guid Id,
    Guid OrderId,
    RefundDecisionType Decision,
    string Reason,
    Guid? RefundPaymentId,
    Guid DecidedByUserId,
    string DecidedByName,
    DateTimeOffset DecidedAt);

public sealed record OrderBillingDto(
    Guid OrderId,
    [property: PriceField] decimal OrderTotal,
    [property: PriceField] decimal Paid,
    [property: PriceField] decimal Pending,
    [property: PriceField] decimal Balance,
    [property: PriceField] decimal Collectable,
    PaymentStatus PaymentStatus,
    IReadOnlyList<InvoiceDto> Invoices,
    IReadOnlyList<PaymentDto> Payments,
    CreditAuthorizationDto? Credit,
    RefundDecisionDto? RefundDecision);

public sealed record ReceivableItemDto(
    Guid OrderId,
    string OrderNo,
    Guid ClientId,
    string ClientName,
    OrderStatus OrderStatus,
    PaymentStatus PaymentStatus,
    [property: PriceField] decimal CreditAmount,
    [property: PriceField] decimal Balance,
    DateOnly DueDate,
    bool IsOverdue);

public sealed record GetOrderBillingQuery(Guid OrderId);

public sealed record CreateInvoiceCommand(
    Guid OrderId,
    InvoiceType Type,
    decimal Amount,
    decimal VatAmount,
    decimal WithholdingAmount,
    string FiscalReceiptNo);

public sealed record RecordPaymentCommand(
    Guid OrderId,
    decimal Amount,
    PaymentMethod Method,
    string Reference,
    string? BankName,
    string? ChequeNo,
    DateTimeOffset ReceivedAt,
    Guid? AttachmentId);

public sealed record ReversePaymentCommand(
    Guid PaymentId,
    string? Reason);

public sealed record AddChequeEventCommand(
    Guid PaymentId,
    ChequeStatus Status,
    string? Reason);

public sealed record AuthorizeCreditCommand(
    Guid OrderId,
    decimal Amount,
    DateOnly DueDate,
    string? Note);

public sealed record RecordRefundDecisionCommand(
    Guid OrderId,
    RefundDecisionType Decision,
    string? Reason,
    Guid? RefundPaymentId);

public sealed record ListReceivablesQuery;
