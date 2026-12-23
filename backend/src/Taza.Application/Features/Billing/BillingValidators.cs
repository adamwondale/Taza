using FluentValidation;

namespace Taza.Application.Features.Billing;

public sealed class CreateInvoiceValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.VatAmount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.WithholdingAmount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.FiscalReceiptNo).NotEmpty().MaximumLength(100);
    }
}

public sealed class RecordPaymentValidator : AbstractValidator<RecordPaymentCommand>
{
    public RecordPaymentValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.Reference).NotEmpty().MaximumLength(120);
        RuleFor(x => x.BankName).MaximumLength(120);
        RuleFor(x => x.ChequeNo).MaximumLength(80);
    }
}

public sealed class ReversePaymentValidator : AbstractValidator<ReversePaymentCommand>
{
    public ReversePaymentValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class AddChequeEventValidator : AbstractValidator<AddChequeEventCommand>
{
    public AddChequeEventValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class AuthorizeCreditValidator : AbstractValidator<AuthorizeCreditCommand>
{
    public AuthorizeCreditValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class RecordRefundDecisionValidator : AbstractValidator<RecordRefundDecisionCommand>
{
    public RecordRefundDecisionValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
