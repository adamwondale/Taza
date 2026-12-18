using Shouldly;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Items;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Items;

[Trait("Phase", "P02")]
public sealed class CreateItemValidatorTests
{
    private readonly CreateItemValidator _validator = new();

    [Fact]
    public async Task Code_Lowercase_IsUppercasedAndAccepted()
    {
        // UT-02-07
        var command = new CreateItemCommand(
            Code: "paper-a4",
            NameEn: "A4 Paper",
            NameAm: "ወረቀት A4",
            Category: "Paper",
            Unit: "sheet",
            StandardCost: 12.50m,
            Active: true);

        _validator.Validate(command).IsValid.ShouldBeTrue();

        var repository = new FakeItemRepository();
        var handler = new CreateItemHandler(TestCurrentUser.For(Role.SecondManager), repository, new FakeUnitOfWork());

        var result = await handler.HandleAsync(command);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Code.ShouldBe("PAPER-A4");
    }

    [Fact]
    public async Task Code_Duplicate_Fails()
    {
        // UT-02-08
        var repository = new FakeItemRepository();
        var existing = Item.Create("PAPER-A4", "A4 Paper", "ወረቀት A4", "Paper", "sheet", 12.50m).Value;
        await repository.AddAsync(existing);

        var handler = new CreateItemHandler(TestCurrentUser.For(Role.SecondManager), repository, new FakeUnitOfWork());

        var result = await handler.HandleAsync(new CreateItemCommand(
            Code: "paper-a4",
            NameEn: "A4 Paper Copy",
            NameAm: "ወረቀት",
            Category: "Paper",
            Unit: "sheet",
            StandardCost: 10m,
            Active: true));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("VALIDATION_FAILED");
        result.Error.Errors.ShouldNotBeNull();
        result.Error.Errors.ShouldContainKey("code");
    }

    [Fact]
    public void ReorderLevel_Negative_Fails()
    {
        // UT-02-09
        var command = new CreateItemCommand(
            Code: "PAPER-A4",
            NameEn: "A4 Paper",
            NameAm: "ወረቀት A4",
            Category: "Paper",
            Unit: "sheet",
            StandardCost: 12.50m,
            Active: true,
            Locations: [new ItemLocationInput("STORE_2F", -1m)]);

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        ValidationErrors.From(result).Code.ShouldBe("VALIDATION_FAILED");
    }

    [Fact]
    public void NameAm_Required()
    {
        // UT-02-10
        var command = new CreateItemCommand(
            Code: "PAPER-A4",
            NameEn: "A4 Paper",
            NameAm: "",
            Category: "Paper",
            Unit: "sheet",
            StandardCost: 12.50m,
            Active: true);

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("nameAm");
    }
}
