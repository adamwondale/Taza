using Shouldly;
using Taza.Domain.Common;

namespace Taza.Domain.Tests.Common;

[Trait("Phase", "P00")]
public sealed class ResultTests
{
    [Fact]
    public void Failure_WithCode_ExposesCodeAndIsNotSuccess()
    {
        // UT-00-01
        var result = Result.Failure(new DomainError("ORDER_INVALID_TRANSITION", "x"));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_INVALID_TRANSITION");
    }

    [Fact]
    public void Success_WithValue_ExposesValue()
    {
        // UT-00-02
        var result = Result.Success(5);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(5);
    }
}
