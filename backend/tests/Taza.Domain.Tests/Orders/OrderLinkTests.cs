using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P12")]
public sealed class OrderLinkTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_CanonicalizesOrderPair_RegardlessOfArgumentOrder()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var user = Guid.CreateVersion7();

        var ab = OrderLink.Create(a, b, user, Now);
        var ba = OrderLink.Create(b, a, user, Now);

        ab.IsSuccess.ShouldBeTrue();
        ba.IsSuccess.ShouldBeTrue();

        ab.Value.OrderId.ShouldBe(ba.Value.OrderId);
        ab.Value.LinkedOrderId.ShouldBe(ba.Value.LinkedOrderId);
        ab.Value.OrderId.CompareTo(ab.Value.LinkedOrderId).ShouldBeLessThan(0);
        ab.Value.Id.ShouldNotBe(Guid.Empty);
        ab.Value.Id.Version.ShouldBe(7);
        ab.Value.CreatedByUserId.ShouldBe(user);
        ab.Value.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_RejectsSelfLink()
    {
        var orderId = Guid.CreateVersion7();
        var user = Guid.CreateVersion7();

        var result = OrderLink.Create(orderId, orderId, user, Now);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Create_RejectsEmptyGuids(bool emptyOrder, bool emptyLinked, bool emptyUser)
    {
        var orderId = emptyOrder ? Guid.Empty : Guid.CreateVersion7();
        var linkedId = emptyLinked ? Guid.Empty : Guid.CreateVersion7();
        var userId = emptyUser ? Guid.Empty : Guid.CreateVersion7();

        var result = OrderLink.Create(orderId, linkedId, userId, Now);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }

    [Fact]
    public void GetOtherOrderId_ReturnsOppositeOrderBidirectionally()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var link = OrderLink.Create(a, b, Guid.CreateVersion7(), Now).Value;

        link.GetOtherOrderId(a).ShouldBe(b);
        link.GetOtherOrderId(b).ShouldBe(a);
    }

    [Fact]
    public void GetOtherOrderId_ThrowsForUnrelatedOrder()
    {
        var link = OrderLink.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now).Value;

        Should.Throw<ArgumentException>(() => link.GetOtherOrderId(Guid.CreateVersion7()));
    }
}
