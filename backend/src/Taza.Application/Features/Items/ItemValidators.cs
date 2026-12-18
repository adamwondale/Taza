using FluentValidation;

namespace Taza.Application.Features.Items;

public sealed class CreateItemValidator : AbstractValidator<CreateItemCommand>
{
    public CreateItemValidator()
    {
        RuleFor(i => i.Code).NotEmpty().MaximumLength(64);
        RuleFor(i => i.NameEn).NotEmpty().MaximumLength(256);
        RuleFor(i => i.NameAm).NotEmpty().MaximumLength(256);
        RuleFor(i => i.Category).NotEmpty().MaximumLength(64);
        RuleFor(i => i.Unit).NotEmpty().MaximumLength(64);
        RuleFor(i => i.StandardCost).GreaterThanOrEqualTo(0m);
        RuleForEach(i => i.Locations).ChildRules(location =>
        {
            location.RuleFor(l => l.LocationCode).NotEmpty().MaximumLength(32);
            location.RuleFor(l => l.ReorderLevel).GreaterThanOrEqualTo(0m);
        }).When(i => i.Locations is not null);
    }
}

public sealed class UpdateItemValidator : AbstractValidator<UpdateItemCommand>
{
    public UpdateItemValidator()
    {
        RuleFor(i => i.Code).NotEmpty().MaximumLength(64);
        RuleFor(i => i.NameEn).NotEmpty().MaximumLength(256);
        RuleFor(i => i.NameAm).NotEmpty().MaximumLength(256);
        RuleFor(i => i.Category).NotEmpty().MaximumLength(64);
        RuleFor(i => i.Unit).NotEmpty().MaximumLength(64);
        RuleFor(i => i.StandardCost).GreaterThanOrEqualTo(0m);
    }
}

public sealed class SetItemLocationsValidator : AbstractValidator<SetItemLocationsCommand>
{
    public SetItemLocationsValidator()
    {
        RuleFor(c => c.Locations).NotNull();
        RuleForEach(c => c.Locations).ChildRules(location =>
        {
            location.RuleFor(l => l.LocationCode).NotEmpty().MaximumLength(32);
            location.RuleFor(l => l.ReorderLevel).GreaterThanOrEqualTo(0m);
        });
    }
}
