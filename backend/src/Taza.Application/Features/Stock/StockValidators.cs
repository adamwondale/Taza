using FluentValidation;

namespace Taza.Application.Features.Stock;

public sealed class StockInValidator : AbstractValidator<StockInCommand>
{
    public StockInValidator()
    {
        RuleFor(x => x.ItemId)
            .NotEmpty()
            .WithMessage("Item is required.");

        RuleFor(x => x.LocationCode)
            .NotEmpty()
            .WithMessage("Location code is required.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0m)
            .WithMessage("Quantity must be greater than zero.");

        When(x => x.UnitCost.HasValue, () =>
        {
            RuleFor(x => x.UnitCost!.Value)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("Unit cost must be zero or greater.");
        });
    }
}

public sealed class CreateDamageRequestValidator : AbstractValidator<CreateDamageRequestCommand>
{
    public CreateDamageRequestValidator()
    {
        RuleFor(x => x.ItemId)
            .NotEmpty()
            .WithMessage("Item is required.");

        RuleFor(x => x.LocationCode)
            .NotEmpty()
            .WithMessage("Location code is required.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0m)
            .WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("Reason is required.");

        RuleFor(x => x.PhotoFileId)
            .NotEmpty()
            .WithMessage("A photo is required for a damage request.");
    }
}

public sealed class DecideDamageRequestValidator : AbstractValidator<DecideDamageRequestCommand>
{
    public DecideDamageRequestValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Damage request id is required.");

        RuleFor(x => x.Decision)
            .NotEmpty()
            .Must(d => string.Equals(d.Trim(), "approve", StringComparison.OrdinalIgnoreCase)
                || string.Equals(d.Trim(), "reject", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Decision must be 'approve' or 'reject'.");
    }
}

public sealed class CreateTransferValidator : AbstractValidator<CreateTransferCommand>
{
    public CreateTransferValidator()
    {
        RuleFor(x => x.ItemId)
            .NotEmpty()
            .WithMessage("Item is required.");

        RuleFor(x => x.From)
            .NotEmpty()
            .WithMessage("Source location is required.");

        RuleFor(x => x.To)
            .NotEmpty()
            .WithMessage("Destination location is required.");

        RuleFor(x => x)
            .Must(x => !string.Equals(x.From.Trim(), x.To.Trim(), StringComparison.OrdinalIgnoreCase))
            .WithMessage("Source and destination locations must be different.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0m)
            .WithMessage("Quantity must be greater than zero.");
    }
}

public sealed class StockCountLineValidator : AbstractValidator<StockCountLineInput>
{
    public StockCountLineValidator()
    {
        // Intentionally do NOT reject negative CountedQty here so negative counts
        // reach StockLedger.Post and return 409 STOCK_NEGATIVE_NOT_ALLOWED (E2E-05-05).
        RuleFor(x => x.ItemId)
            .NotEmpty()
            .WithMessage("Item is required.");
    }
}

public sealed class SubmitStockCountValidator : AbstractValidator<SubmitStockCountCommand>
{
    public SubmitStockCountValidator()
    {
        RuleFor(x => x.LocationCode)
            .NotEmpty()
            .WithMessage("Location code is required.");

        RuleFor(x => x.Lines)
            .NotEmpty()
            .WithMessage("At least one count line is required.");

        RuleForEach(x => x.Lines).SetValidator(new StockCountLineValidator());
    }
}
