using System.Text.Json;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Taza.Domain.Common;

namespace Taza.Api.Errors;

public static class ProblemDetailsMapper
{
    public static IResult ToResult(DomainError error)
    {
        var problem = Map(error);
        return Results.Json(problem, statusCode: problem.Status, contentType: "application/problem+json");
    }

    public static ProblemDetails Map(DomainError error)
    {
        var status = MapStatusCode(error.Code);
        var problem = new ProblemDetails
        {
            Status = status,
            Title = error.Code,
            Detail = error.Message
        };

        problem.Extensions["code"] = error.Code;

        if (error.Errors is not null)
        {
            problem.Extensions["errors"] = error.Errors;
        }

        return problem;
    }

    public static ProblemDetails Map(ValidationResult validationResult)
    {
        IReadOnlyDictionary<string, string[]> errors = validationResult.Errors
            .GroupBy(f => string.IsNullOrEmpty(f.PropertyName)
                ? string.Empty
                : JsonNamingPolicy.CamelCase.ConvertName(f.PropertyName))
            .ToDictionary(
                g => g.Key,
                g => g.Select(f => f.ErrorMessage).ToArray());

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "VALIDATION_FAILED",
            Detail = "One or more validation errors occurred."
        };

        problem.Extensions["code"] = "VALIDATION_FAILED";
        problem.Extensions["errors"] = errors;

        return problem;
    }

    private static int MapStatusCode(string code)
    {
        if (code == "VALIDATION_FAILED" || code.EndsWith("_REQUIRED", StringComparison.Ordinal))
        {
            return StatusCodes.Status400BadRequest;
        }

        return code switch
        {
            "AUTH_INVALID_CREDENTIALS" or "AUTH_UNAUTHENTICATED" => StatusCodes.Status401Unauthorized,
            "AUTH_FORBIDDEN" or "ORDER_NOT_ASSIGNED" => StatusCodes.Status403Forbidden,
            "NOT_FOUND" or "USER_NOT_FOUND" => StatusCodes.Status404NotFound,
            "AUTH_RATE_LIMITED" => StatusCodes.Status429TooManyRequests,
            "SERVICE_UNAVAILABLE" => StatusCodes.Status503ServiceUnavailable,
            "CONCURRENCY_CONFLICT" or "USER_DUPLICATE_USERNAME" => StatusCodes.Status409Conflict,
            _ when code.StartsWith("ORDER_", StringComparison.Ordinal)
                || code.StartsWith("STOCK_", StringComparison.Ordinal)
                || code.StartsWith("PAYMENT_", StringComparison.Ordinal) => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
    }
}
