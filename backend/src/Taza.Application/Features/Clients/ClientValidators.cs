using FluentValidation;
using Taza.Domain.Clients;

namespace Taza.Application.Features.Clients;

public sealed class CreateClientValidator : AbstractValidator<CreateClientCommand>
{
    public CreateClientValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(256);
        RuleFor(c => c.Type).IsInEnum();
        RuleFor(c => c.Phones)
            .NotNull()
            .Must(phones => phones is { Count: > 0 })
            .WithMessage("At least one phone number is required.")
            .Must(phones => phones is not null && phones.All(PhoneNormalizer.IsValidEthiopian))
            .WithMessage("Enter a valid Ethiopian phone number.");
        RuleFor(c => c.ContactPerson).MaximumLength(256);
        RuleFor(c => c.Telegram).MaximumLength(128);
        RuleFor(c => c.WhatsApp).MaximumLength(128);
        RuleFor(c => c.Email).EmailAddress().MaximumLength(256).When(c => !string.IsNullOrWhiteSpace(c.Email));
        RuleFor(c => c.Address).MaximumLength(512);
        RuleFor(c => c.Tin).MaximumLength(64);
        RuleFor(c => c.CreditLimit).Must(limit => limit is null or >= 0m)
            .WithMessage("Credit limit cannot be negative.");
        RuleFor(c => c.Notes).MaximumLength(2000);
    }
}

public sealed class UpdateClientValidator : AbstractValidator<UpdateClientCommand>
{
    public UpdateClientValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(256);
        RuleFor(c => c.Type).IsInEnum();
        RuleFor(c => c.Phones)
            .NotNull()
            .Must(phones => phones is { Count: > 0 })
            .WithMessage("At least one phone number is required.")
            .Must(phones => phones is not null && phones.All(PhoneNormalizer.IsValidEthiopian))
            .WithMessage("Enter a valid Ethiopian phone number.");
        RuleFor(c => c.ContactPerson).MaximumLength(256);
        RuleFor(c => c.Telegram).MaximumLength(128);
        RuleFor(c => c.WhatsApp).MaximumLength(128);
        RuleFor(c => c.Email).EmailAddress().MaximumLength(256).When(c => !string.IsNullOrWhiteSpace(c.Email));
        RuleFor(c => c.Address).MaximumLength(512);
        RuleFor(c => c.Tin).MaximumLength(64);
        RuleFor(c => c.CreditLimit).Must(limit => limit is null or >= 0m)
            .WithMessage("Credit limit cannot be negative.");
        RuleFor(c => c.Notes).MaximumLength(2000);
    }
}
