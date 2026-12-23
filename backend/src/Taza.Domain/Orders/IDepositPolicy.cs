namespace Taza.Domain.Orders;

public interface IDepositPolicy
{
    bool IsSatisfied(Order order);
}

public sealed class DefaultDepositPolicy : IDepositPolicy
{
    public bool IsSatisfied(Order order) =>
        order.PaymentTerms is PaymentTerms.OnDelivery or PaymentTerms.Credit
        || order.DepositGate != DepositGate.BeforeDesign;
}

public static class DepositPolicy
{
    public static bool IsSatisfied(Order order, decimal paidAmount)
    {
        ArgumentNullException.ThrowIfNull(order);

        return order.PaymentTerms switch
        {
            PaymentTerms.OnDelivery or PaymentTerms.Credit => true,
            PaymentTerms.FullUpfront => paidAmount >= order.TotalAmount,
            PaymentTerms.Deposit => paidAmount >= Math.Round(
                order.TotalAmount * order.DepositPercent / 100m,
                2,
                MidpointRounding.AwayFromZero),
            _ => false,
        };
    }
}
