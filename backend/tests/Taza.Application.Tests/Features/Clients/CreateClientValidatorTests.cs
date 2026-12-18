using Shouldly;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Clients;
using Taza.Domain.Clients;

namespace Taza.Application.Tests.Features.Clients;

[Trait("Phase", "P02")]
public sealed class CreateClientValidatorTests
{
    private readonly CreateClientValidator _validator = new();

    [Fact]
    public void Name_Empty_Fails()
    {
        // UT-02-01
        var command = new CreateClientCommand(
            Name: "",
            Type: ClientType.Company,
            Phones: ["0911222333"]);

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("name");
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("0811000001")]
    [InlineData("+251811000001")]
    [InlineData("091100000")]
    [InlineData("251911000001")]
    public void Phone_InvalidEthiopianFormat_Fails(string phone)
    {
        // UT-02-02
        var command = new CreateClientCommand(
            Name: "Abebe Printing Buyer",
            Type: ClientType.Company,
            Phones: [phone]);

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("phones");
    }

    [Theory]
    [InlineData("0911000001")]
    [InlineData("0711000001")]
    [InlineData("+251911000001")]
    [InlineData("+251711000001")]
    public void Phone_ValidFormats_Pass(string phone)
    {
        // UT-02-03
        var command = new CreateClientCommand(
            Name: "Abebe Printing Buyer",
            Type: ClientType.Company,
            Phones: [phone]);

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeTrue();
    }
}
