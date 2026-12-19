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
