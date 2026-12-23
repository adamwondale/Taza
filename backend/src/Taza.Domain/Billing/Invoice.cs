using Taza.Domain.Common;
using Taza.Domain.Orders;

namespace Taza.Domain.Billing;

public sealed class Invoice
{
    private Invoice()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public InvoiceType Type { get; private set; }

    public decimal Amount { get; private set; }

    public decimal VatAmount { get; private set; }

    public decimal WithholdingAmount { get; private set; }

    public string FiscalReceiptNo { get; private set; } = string.Empty;

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<Invoice> Create(
        Guid orderId,
        OrderStatus orderStatus,
        decimal orderTotal,
        IReadOnlyList<Invoice> existingInvoices,
        InvoiceType type,
        decimal amount,
        decimal vatAmount,
        decimal withholdingAmount,
        string? fiscalReceiptNo,
        Guid createdByUserId,
        DateTimeOffset createdAt)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<Invoice>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (amount <= 0m)
        {
            return Result.Failure<Invoice>(new DomainError(
                "VALIDATION_FAILED",
                "Invoice amount must be greater than zero."));
        }

        if (vatAmount < 0m)
        {
            return Result.Failure<Invoice>(new DomainError(
                "VALIDATION_FAILED",
                "VAT amount cannot be negative."));
        }

        if (withholdingAmount < 0m)
        {
            return Result.Failure<Invoice>(new DomainError(
                "VALIDATION_FAILED",
                "Withholding amount cannot be negative."));
        }

        if (string.IsNullOrWhiteSpace(fiscalReceiptNo))
        {
            return Result.Failure<Invoice>(new DomainError(
                "VALIDATION_FAILED",
                "Fiscal receipt number is required."));
        }

        if (type == InvoiceType.Final)
        {
            if (orderStatus is not (
                OrderStatus.ProductionCompleted
                or OrderStatus.ReadyForDelivery
                or OrderStatus.DeliveredAndClosed))
            {
                return Result.Failure<Invoice>(new DomainError(
                    "PAYMENT_FINAL_INVOICE_LOCKED",
                    "Final invoice can only be issued from ProductionCompleted onward."));
            }

            if (existingInvoices.Any(i => i.Type == InvoiceType.Final))
            {
                return Result.Failure<Invoice>(new DomainError(
                    "PAYMENT_FINAL_INVOICE_EXISTS",
                    "A final invoice already exists for this order."));
            }
        }

        var existingSum = existingInvoices.Sum(i => i.Amount);
        if (existingSum + amount > orderTotal)
        {
            return Result.Failure<Invoice>(new DomainError(
                "PAYMENT_INVOICE_TOTAL_EXCEEDED",
                "Total invoice amount cannot exceed the order total."));
        }

        var invoice = new Invoice
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Type = type,
            Amount = amount,
            VatAmount = vatAmount,
            WithholdingAmount = withholdingAmount,
            FiscalReceiptNo = fiscalReceiptNo.Trim(),
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt,
        };

        return Result.Success(invoice);
    }
}
