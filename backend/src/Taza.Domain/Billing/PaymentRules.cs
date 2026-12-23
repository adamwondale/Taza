using Taza.Domain.Orders;

namespace Taza.Domain.Billing;

public sealed record PaymentSummary(
    decimal Paid,
    decimal Pending,
    decimal Balance,
    decimal Collectable,
    PaymentStatus Status);

public static class PaymentRules
{
    public static bool IsCountedPaid(Payment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (payment.ReversalOfPaymentId is not null)
        {
            return true;
        }

        return payment.Method switch
        {
            PaymentMethod.Cash => true,
            PaymentMethod.BankTransfer => true,
            PaymentMethod.Cheque => payment.GetCurrentChequeStatus() == ChequeStatus.Cleared,
            _ => false,
        };
    }

    public static bool IsPendingCheque(Payment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (payment.Method != PaymentMethod.Cheque
            || payment.ReversalOfPaymentId is not null
            || payment.Amount <= 0m)
        {
            return false;
        }

        return payment.GetCurrentChequeStatus() is ChequeStatus.Received or ChequeStatus.Deposited;
    }

    public static PaymentSummary Calculate(
        decimal orderTotal,
        OrderStatus orderStatus,
        IReadOnlyList<Payment> payments,
        CreditAuthorization? credit,
        RefundDecision? refundDecision,
        DateOnly today)
    {
        var paid = 0m;
        var pending = 0m;

        foreach (var payment in payments)
        {
            if (IsCountedPaid(payment))
            {
                paid += payment.Amount;
            }
            else if (IsPendingCheque(payment))
            {
                pending += payment.Amount;
            }
        }

        var balance = orderTotal - paid;
        var collectable = balance - pending;

        PaymentStatus status;
        if (orderStatus == OrderStatus.Cancelled && paid > 0m && refundDecision is null)
        {
            status = PaymentStatus.RefundDue;
        }
        else if (balance <= 0m && paid >= orderTotal)
        {
            status = PaymentStatus.Paid;
        }
        else if (credit is not null && credit.DueDate < today && balance > 0m)
        {
            status = PaymentStatus.Overdue;
        }
        else if (credit is not null && balance > 0m)
        {
            status = PaymentStatus.CreditAuthorized;
        }
        else if (paid > 0m)
        {
            status = PaymentStatus.Partial;
        }
        else
        {
            status = PaymentStatus.Unpaid;
        }

        return new PaymentSummary(paid, pending, balance, collectable, status);
    }
}
