using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Orders;
using Taza.Domain.Orders;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P03")]
public sealed class CreateOrderValidatorTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);

    private static CreateOrderValidator CreateValidator() =>
        new(new FakeTimeProvider(FixedUtcNow));

    private static CreateOrderCommand ValidCommand(
        DateOnly? deadline = null,
        PaymentTerms paymentTerms = PaymentTerms.OnDelivery,
        int depositPercent = 50,
        IReadOnlyList<OrderLineInputDto>? lines = null) =>
        new(
            ClientId: Guid.CreateVersion7(),
            Title: "Flyers",
            Specifications: new OrderSpecificationsDto("Glossy 130gsm"),
            Deadline: deadline ?? new DateOnly(2026, 12, 5),
            Priority: OrderPriority.Normal,
            PaymentTerms: paymentTerms,
            DepositPercent: depositPercent,
            DepositGate: DepositGate.BeforeProduction,
            SampleRequired: true,
            Discount: 0m,
            Lines: lines ??
            [
                new OrderLineInputDto(OrderLineKind.Print, "A4 flyer", 1000m, "sheet", 12.50m),
            ]);

    [Fact]
    public void Deadline_InPast_Fails()
    {
        // UT-03-07
        var validator = CreateValidator();
        var command = ValidCommand(deadline: new DateOnly(2026, 11, 27));

        var result = validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("deadline");
    }

    [Fact]
    public void LineQuantity_Zero_Fails()
    {
        // UT-03-08
        var validator = CreateValidator();
        var command = ValidCommand(lines:
        [
            new OrderLineInputDto(OrderLineKind.Print, "A4 flyer", 0m, "sheet", 12.50m),
        ]);

        var result = validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void DepositPercent_Outside1To100_FailsWhenTermsDeposit(int depositPercent)
    {
        // UT-03-09
        var validator = CreateValidator();
        var command = ValidCommand(paymentTerms: PaymentTerms.Deposit, depositPercent: depositPercent);

        var result = validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("depositPercent");
    }

    [Fact]
    public void GarmentLineSizeBreakdown_MustSumToLineQuantity()
    {
        // UT-03-10
        var validator = CreateValidator();
        var command = ValidCommand(lines:
        [
            new OrderLineInputDto(
                OrderLineKind.Garment,
                "Polo T-Shirt",
                100m,
                "pcs",
                350m,
                new Dictionary<string, decimal>
                {
                    ["S"] = 40m,
                    ["M"] = 40m,
                    ["L"] = 10m,
                }),
        ]);

        var result = validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
    }

    [Fact]
    public void ServiceLinesOnly_Fails()
    {
        // UT-03-26
        var validator = CreateValidator();
        var command = ValidCommand(lines:
        [
            new OrderLineInputDto(OrderLineKind.Service, "Design fee", 1m, "job", 2000m),
        ]);

        var result = validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        var error = ValidationErrors.From(result);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Errors.ShouldNotBeNull();
        error.Errors.ShouldContainKey("lines");
    }
}
