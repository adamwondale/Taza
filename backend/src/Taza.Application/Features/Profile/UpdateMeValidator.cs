using FluentValidation;

namespace Taza.Application.Features.Profile;

public sealed class UpdateMeValidator : AbstractValidator<UpdateMeCommand>
{
    public UpdateMeValidator()
    {
        RuleFor(command => command.Language)
            .Must(language => language is null or "am" or "en")
            .WithMessage("Language must be am or en.");
        RuleFor(command => command.CalendarPref)
            .Must(calendar => calendar is null or "ethiopian" or "gregorian")
            .WithMessage("Choose an Ethiopian or Gregorian calendar.");
    }
}
