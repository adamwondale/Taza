namespace Taza.Domain.Billing;

public enum InvoiceType
{
    Deposit,
    Final,
}

public enum PaymentMethod
{
    Cash,
    BankTransfer,
    Cheque,
}

public enum ChequeStatus
{
    Received,
    Deposited,
    Cleared,
    Bounced,
}

public enum RefundDecisionType
{
    Refund,
    Retain,
}
