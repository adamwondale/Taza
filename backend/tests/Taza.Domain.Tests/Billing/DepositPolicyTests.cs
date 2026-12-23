using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Billing;

public sealed class DepositPolicyTests
{
    private static readonly Guid ClientId = Guid.CreateVersion7();
    private static readonly Guid ActorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 20);

    private static Order CreateOrder(PaymentTerms terms, int depositPercent = 50)
    {
        var result = Order.Create(
            "TZ-2026-00901",
            ClientId,
            "Deposit Policy Order",
            null,
            Deadline,
            terms,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 10m, "pcs", 5_000m)],
            ActorId,
            CreatedAt,
            depositPercent: terms == PaymentTerms.Deposit ? depositPercent : null,
            depositGate: DepositGate.BeforeProduction);
        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        return result.Value;
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void Deposit50_With25000Of50000_Satisfied()
    {
        // UT-09-11
        var order = CreateOrder(PaymentTerms.Deposit, 50);

        DepositPolicy.IsSatisfied(order, 25_000m).ShouldBeTrue();
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void Deposit50_With24999_NotSatisfied()
    {
        // UT-09-12
        var order = CreateOrder(PaymentTerms.Deposit, 50);

        DepositPolicy.IsSatisfied(order, 24_999m).ShouldBeFalse();
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void FullUpfront_Needs100Percent()
    {
        // UT-09-13
        var order = CreateOrder(PaymentTerms.FullUpfront);

        DepositPolicy.IsSatisfied(order, 49_999m).ShouldBeFalse();
        DepositPolicy.IsSatisfied(order, 50_000m).ShouldBeTrue();
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void OnDelivery_AlwaysSatisfied()
    {
        // UT-09-14
        var order = CreateOrder(PaymentTerms.OnDelivery);

        DepositPolicy.IsSatisfied(order, 0m).ShouldBeTrue();
    }
}
