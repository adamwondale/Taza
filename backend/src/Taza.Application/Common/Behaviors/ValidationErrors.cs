using System.Text.Json;
using FluentValidation.Results;
using Taza.Domain.Common;

namespace Taza.Application.Common.Behaviors;

internal static class ValidationErrors
{
    public static DomainError From(ValidationResult validation) =>
        new("VALIDATION_FAILED", "One or more validation errors occurred.",
            validation.Errors
                .GroupBy(error => JsonNamingPolicy.CamelCase.ConvertName(error.PropertyName))
                .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray()));

    public static DomainError For(string field, string message) =>
        new("VALIDATION_FAILED", "One or more validation errors occurred.",
            new Dictionary<string, string[]> { [field] = [message] });
}
