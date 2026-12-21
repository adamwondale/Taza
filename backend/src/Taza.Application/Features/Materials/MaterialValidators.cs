using FluentValidation;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Materials;

public sealed class MaterialLineInputValidator : AbstractValidator<MaterialLineInput>
{
    public MaterialLineInputValidator()
    {
        RuleFor(x => x.Quantity)
            .GreaterThan(0m)
            .WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(MaterialRequirement.DescriptionMaxLength);

        RuleFor(x => x.Unit)
            .NotEmpty()
            .MaximumLength(MaterialRequirement.UnitMaxLength);

        RuleFor(x => x.ItemId)
            .Must(id => id is not null && id != Guid.Empty)
            .When(x => x.Source == MaterialSource.Taza)
            .WithMessage("Item is required for Taza-supplied materials.");
    }
}

public sealed class ReplaceOrderMaterialsValidator : AbstractValidator<ReplaceOrderMaterialsCommand>
{
    public ReplaceOrderMaterialsValidator()
    {
        RuleForEach(x => x.Lines).SetValidator(new MaterialLineInputValidator());
    }
}

public sealed class RecordClientReceiptValidator : AbstractValidator<RecordClientReceiptCommand>
{
    public RecordClientReceiptValidator()
    {
        RuleFor(x => x.QtyReceived)
            .GreaterThan(0m)
            .WithMessage("Received quantity must be greater than zero.");

        RuleFor(x => x.ConditionNote)
            .MaximumLength(ClientMaterialReceipt.ConditionNoteMaxLength);
    }
}
