using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P04")]
public sealed class ProofTests
{
    private static readonly Guid ClientId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid FirstManagerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid DesignerId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid File1Id = Guid.Parse("55555555-5555-5555-5555-555555555551");
    private static readonly Guid File2Id = Guid.Parse("55555555-5555-5555-5555-555555555552");
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ActionAt = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 5);

    private static Order CreateOrder() =>
        Order.Create(
            "TZ-2026-00040",
            ClientId,
            "Proof Versioning Order",
            null,
            Deadline,
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 100m, "sheet", 10m)],
            FirstManagerId,
            CreatedAt).Value;

    [Fact]
    public void Upload_SecondTime_CreatesVersion2()
    {
        // UT-04-15
        var order = CreateOrder();

        var first = order.AddProof(DesignerId, [File1Id], ActionAt);
        var second = order.AddProof(DesignerId, [File2Id], ActionAt.AddMinutes(10));

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        order.Proofs.Select(p => p.Version).ShouldBe([1, 2]);
        order.Proofs[0].FileIds.ShouldBe([File1Id]);
        order.Proofs[1].FileIds.ShouldBe([File2Id]);
    }

    [Fact]
    public void Approve_FlagsLatestSharedVersionOnly()
    {
        // UT-04-16
        var order = CreateOrder();

        order.AddProof(DesignerId, [File1Id], ActionAt).IsSuccess.ShouldBeTrue();
        order.MarkProofShared(ShareChannel.Telegram, FirstManagerId, ActionAt.AddMinutes(5)).IsSuccess.ShouldBeTrue();

        order.AddProof(DesignerId, [File2Id], ActionAt.AddMinutes(15)).IsSuccess.ShouldBeTrue();
        order.MarkProofShared(ShareChannel.WhatsApp, FirstManagerId, ActionAt.AddMinutes(20)).IsSuccess.ShouldBeTrue();

        var approvalResult = order.ApproveLatestSharedProof();

        approvalResult.IsSuccess.ShouldBeTrue();
        order.Proofs.Count.ShouldBe(2);
        order.Proofs[0].Version.ShouldBe(1);
        order.Proofs[0].IsApproved.ShouldBeFalse();
        order.Proofs[1].Version.ShouldBe(2);
        order.Proofs[1].IsApproved.ShouldBeTrue();
    }

    [Fact]
    public void Delete_ApprovedProof_Fails()
    {
        // UT-04-17
        var order = CreateOrder();

        var proofResult = order.AddProof(DesignerId, [File1Id], ActionAt);
        proofResult.IsSuccess.ShouldBeTrue();
        order.MarkProofShared(ShareChannel.Telegram, FirstManagerId, ActionAt.AddMinutes(5)).IsSuccess.ShouldBeTrue();
        order.ApproveLatestSharedProof().IsSuccess.ShouldBeTrue();

        var deleteResult = order.DeleteProof(proofResult.Value.Id);

        deleteResult.IsSuccess.ShouldBeFalse();
        deleteResult.Error.ShouldNotBeNull();
        deleteResult.Error.Code.ShouldBe("ORDER_LOCKED");
        order.Proofs.Count.ShouldBe(1);
    }
}
