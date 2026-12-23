using Shouldly;
using Taza.Domain.Notifications;

namespace Taza.Domain.Tests.Notifications;

public sealed class MuteTests
{
    [Fact]
    [Trait("Phase", "P11")]
    public void MutedNonCriticalType_NotDelivered()
    {
        // UT-11-08
        var muted = new[] { NotificationTypes.OrderCreated };

        NotificationTypes.ShouldDeliver(NotificationTypes.OrderCreated, muted).ShouldBeFalse();
        NotificationTypes.ShouldDeliver(NotificationTypes.ProofUploaded, muted).ShouldBeTrue();
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void CriticalType_IgnoresMute()
    {
        // UT-11-09
        string[] muted =
        [
            NotificationTypes.ProductionCompleted,
            NotificationTypes.DesignerAssigned,
            NotificationTypes.TicketAssigned,
            NotificationTypes.TicketCreated,
            NotificationTypes.ClientDecisionLogged,
            NotificationTypes.DesignChangesRequested,
            NotificationTypes.SampleApproved,
            NotificationTypes.StockOut,
        ];

        foreach (var eventType in muted)
        {
            NotificationTypes.IsCritical(eventType).ShouldBeTrue();
            NotificationTypes.ShouldDeliver(eventType, muted).ShouldBeTrue();
        }
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void ValidateMutedTypes_RejectsCriticalAndUnknownTypes()
    {
        var unknownResult = NotificationTypes.ValidateMutedTypes(["not_a_real_event"]);
        unknownResult.IsSuccess.ShouldBeFalse();

        var criticalResult = NotificationTypes.ValidateMutedTypes([NotificationTypes.ProductionCompleted]);
        criticalResult.IsSuccess.ShouldBeFalse();

        var validResult = NotificationTypes.ValidateMutedTypes([NotificationTypes.OrderCreated, NotificationTypes.PaymentReceived]);
        validResult.IsSuccess.ShouldBeTrue();
        validResult.Value.ShouldBe([NotificationTypes.OrderCreated, NotificationTypes.PaymentReceived]);
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void Outbox_RecordFailure_AppliesBackoffAndTransitionsToFailedAtMaxAttempts()
    {
        var now = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);
        var entry = NotificationOutbox.Create(
            Guid.CreateVersion7(),
            NotificationTypes.ProductionCompleted,
            NotificationChannels.Telegram,
            "Production completed",
            "Order TZ-1 complete /orders/1",
            "order",
            Guid.CreateVersion7(),
            now,
            telegramChatId: 123456L);

        entry.Status.ShouldBe(OutboxStatus.Pending);
        entry.RecordFailure("timeout 1", now, maxAttempts: 2);
        entry.Status.ShouldBe(OutboxStatus.Pending);
        entry.AttemptCount.ShouldBe(1);
        entry.NextAttemptAt.ShouldBe(now.AddSeconds(60));
        entry.LastError.ShouldBe("timeout 1");

        var later = now.AddMinutes(2);
        entry.RecordFailure("timeout 2", later, maxAttempts: 2);
        entry.Status.ShouldBe(OutboxStatus.Failed);
        entry.AttemptCount.ShouldBe(2);
        entry.LastError.ShouldBe("timeout 2");
    }
}
