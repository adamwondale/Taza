using FluentValidation;
using Taza.Domain.Common;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Orders;

public sealed class OrderLineInputValidator : AbstractValidator<OrderLineInputDto>
{
    public OrderLineInputValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(512);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Quantity).GreaterThan(0m);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m);

        When(x => x.Kind == OrderLineKind.Garment, () =>
        {
            RuleFor(x => x.SizeBreakdown)
                .NotNull()
                .Must(sizes => sizes is { Count: > 0 })
                .WithMessage("Garment lines require a size breakdown.")
                .Must(sizes => sizes is not null && sizes.All(kv => !string.IsNullOrWhiteSpace(kv.Key) && kv.Value > 0m))
                .WithMessage("Size breakdown entries must have non-empty names and positive quantities.")
                .Must((line, sizes) => sizes is not null && sizes.Values.Sum() == line.Quantity)
                .WithMessage("Garment size breakdown must sum to the line quantity.");
        });

        When(x => x.Kind != OrderLineKind.Garment, () =>
        {
            RuleFor(x => x.SizeBreakdown)
                .Must(sizes => sizes is null || sizes.Count == 0)
                .WithMessage("Only garment lines may specify a size breakdown.");
        });
    }
}

public abstract class OrderWriteValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IOrderWriteCommand
{
    protected OrderWriteValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Specifications)
            .Must(s => s?.Description is null || s.Description.Length <= 4000)
            .WithMessage("Specifications description cannot exceed 4000 characters.");
        RuleFor(x => x.Deadline)
            .Must(d => d >= timeProvider.GetAddisAbabaToday())
            .WithMessage("Deadline cannot be in the past.");
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.PaymentTerms).IsInEnum();
        RuleFor(x => x.DepositGate).IsInEnum();
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.DepositPercent)
            .InclusiveBetween(1, 100)
            .When(x => x.PaymentTerms == PaymentTerms.Deposit);
        RuleFor(x => x.DepositPercent)
            .InclusiveBetween(0, 100)
            .When(x => x.PaymentTerms != PaymentTerms.Deposit);
        RuleFor(x => x.Lines)
            .NotNull()
            .Must(lines => lines is { Count: > 0 })
            .WithMessage("At least one order line is required.")
            .Must(lines => lines is not null && lines.Any(l => l.Kind is OrderLineKind.Print or OrderLineKind.Garment))
            .WithMessage("Order must contain at least one Print or Garment line.");
        RuleForEach(x => x.Lines!)
            .SetValidator(new OrderLineInputValidator())
            .When(x => x.Lines is not null);
    }
}

public sealed class CreateOrderValidator(TimeProvider timeProvider)
    : OrderWriteValidator<CreateOrderCommand>(timeProvider);

public sealed class UpdateOrderValidator : OrderWriteValidator<UpdateOrderCommand>
{
    public UpdateOrderValidator(TimeProvider timeProvider)
        : base(timeProvider)
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class MarkProofSharedValidator : AbstractValidator<MarkProofSharedCommand>
{
    public MarkProofSharedValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Channel).IsInEnum().When(x => x.Channel is not null);
    }
}

public sealed class LogDesignDecisionValidator : AbstractValidator<LogDesignDecisionCommand>
{
    public LogDesignDecisionValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Decision).IsInEnum().When(x => x.Decision is not null);
        RuleFor(x => x.Outcome).IsInEnum().When(x => x.Outcome is not null);
        RuleFor(x => x.ClientContact).MaximumLength(256);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}

public sealed class LogSampleDecisionValidator : AbstractValidator<LogSampleDecisionCommand>
{
    public LogSampleDecisionValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Decision).IsInEnum().When(x => x.Decision is not null);
        RuleFor(x => x.Scope).IsInEnum().When(x => x.Scope is not null);
        RuleFor(x => x.Outcome).IsInEnum().When(x => x.Outcome is not null);
        RuleFor(x => x.ClientContact).MaximumLength(256);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}
