using FluentValidation.Results;
using Shouldly;
using Taza.Api.Errors;
using Taza.Domain.Common;

namespace Taza.Application.Tests.Errors;

[Trait("Phase", "P00")]
public sealed class ProblemDetailsMapperTests
{
    [Fact]
    public void Map_DomainErrorWithConflictCode_Returns409WithCode()
    {
        // UT-00-05
        var problem = ProblemDetailsMapper.Map(new DomainError("ORDER_INVALID_TRANSITION", "invalid"));

        problem.Status.ShouldBe(409);
        problem.Extensions["code"]?.ToString().ShouldBe("ORDER_INVALID_TRANSITION");
    }

    [Fact]
    public void Map_ValidationError_Returns400WithFieldErrors()
    {
        // UT-00-06
        var validationResult = new ValidationResult(
        [
            new ValidationFailure("Title", "Required")
        ]);

        var problem = ProblemDetailsMapper.Map(validationResult);

        problem.Status.ShouldBe(400);
        problem.Extensions["code"]?.ToString().ShouldBe("VALIDATION_FAILED");
        var errors = problem.Extensions["errors"].ShouldBeAssignableTo<IReadOnlyDictionary<string, string[]>>();
        errors.ShouldNotBeNull();
        errors.ContainsKey("title").ShouldBeTrue();
        errors["title"].ShouldContain("Required");
    }
}
