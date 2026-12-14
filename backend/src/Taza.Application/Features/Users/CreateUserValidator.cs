using FluentValidation;
using Taza.Domain.Users;

namespace Taza.Application.Features.Users;

public sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(command => command.UserName)
            .NotEmpty()
            .MaximumLength(256)
            .Matches(@"\A[A-Za-z0-9._@+\-]+\z")
            .WithMessage("Enter a valid username.");
        RuleFor(command => command.Name).NotEmpty().MaximumLength(256);
        RuleFor(command => command.Role).IsInEnum();
        RuleFor(command => command.Floor)
            .Must((command, floor) => FloorRules.IsValidFloor(command.Role, floor))
            .WithMessage("Choose the floor assigned to this role.");
        RuleFor(command => command.Password)
            .Must(UserFields.IsPasswordValid)
            .WithMessage("Password length must be between 8 and 1024 characters.");
        RuleFor(command => command.Phone)
            .Must(UserFields.IsPhoneValid)
            .WithMessage("Enter a valid phone number.");
    }
}
