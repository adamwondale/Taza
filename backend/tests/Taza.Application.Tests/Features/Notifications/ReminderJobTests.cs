using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Notifications;
using Taza.Domain.Notifications;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Notifications;

[Trait("Phase", "P11")]
public sealed class ReminderJobTests
{
    private static readonly Guid FmId = Guid.CreateVersion7();
    private static readonly Guid SmId = Guid.CreateVersion7();
    private static readonly Guid AccountantId = Guid.CreateVersion7();
    private static readonly Guid DesignerId = Guid.CreateVersion7();

    private static List<NotificationUserInfo> DefaultUsers() =>
    [
        new(FmId, Role.FirstManager, 0, true, "en", null, []),
        new(SmId, Role.SecondManager, 0, true, "en", null, []),
        new(AccountantId, Role.Accountant, 0, true, "en", null, []),
        new(DesignerId, Role.Designer, 0, true, "en", null, []),
    ];

    [Fact]
    public async Task DeadlineInTwoDays_NotifiesFmSmAssignee()
    {
        // Monday 2026-12-21 08:00 EAT
        var now = new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.FromHours(3));
        var clock = new FakeTimeProvider(now);
        var orderId = Guid.CreateVersion7();

        var source = new FakeReminderSource
        {
            OpenOrders = [new DeadlineReminderCandidate(orderId, "TZ-2026-0010", new DateOnly(2026, 12, 23), DesignerId)],
        };
        var outbox = new OutboxTests.InMemoryOutboxRepository();
        var job = CreateJob(clock, source, outbox);

        var result = await job.RunDailyRemindersAsync();

        result.DeadlineAlerts.ShouldBe(1);
        var inApp = outbox.Items.Where(x => x.Channel == NotificationChannels.InApp).ToList();
        inApp.Count.ShouldBe(3);
        inApp.Select(x => x.UserId).ShouldBe([FmId, SmId, DesignerId], ignoreOrder: true);
        inApp.ShouldAllBe(x => x.EventType == NotificationTypes.DeadlineInTwoDays);

        // Idempotent when re-run same day
        var secondRun = await job.RunDailyRemindersAsync();
        secondRun.EnqueuedCount.ShouldBe(0);
        outbox.Items.Count.ShouldBe(3);
    }

    [Fact]
    public async Task ClientDecisionPendingThreeDays_NotifiesFm()
    {
        var now = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.FromHours(3));
        var clock = new FakeTimeProvider(now);
        var orderId = Guid.CreateVersion7();

        var source = new FakeReminderSource
        {
            PendingDecisions = [new PendingDecisionCandidate(orderId, "TZ-2026-0011", now.AddDays(-3))],
        };
        var outbox = new OutboxTests.InMemoryOutboxRepository();
        var job = CreateJob(clock, source, outbox);

        var result = await job.RunDailyRemindersAsync();

        result.DecisionAlerts.ShouldBe(1);
        var inApp = outbox.Items.Where(x => x.Channel == NotificationChannels.InApp).ToList();
        inApp.Count.ShouldBe(1);
        inApp[0].UserId.ShouldBe(FmId);
        inApp[0].EventType.ShouldBe(NotificationTypes.ClientDecisionPending);
    }

    [Fact]
    public async Task ClientDecisionPendingTwoDays_NoReminder()
    {
        var now = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.FromHours(3));
        var clock = new FakeTimeProvider(now);
        var orderId = Guid.CreateVersion7();

        var source = new FakeReminderSource
        {
            PendingDecisions = [new PendingDecisionCandidate(orderId, "TZ-2026-0012", now.AddDays(-2))],
        };
        var outbox = new OutboxTests.InMemoryOutboxRepository();
        var job = CreateJob(clock, source, outbox);

        var result = await job.RunDailyRemindersAsync();

        result.DecisionAlerts.ShouldBe(0);
        outbox.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task OverdueCredit_DailyAccountant_WeeklySmOnMonday()
    {
        var orderId = Guid.CreateVersion7();
        var monday = new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.FromHours(3));
        var tuesday = new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.FromHours(3));
        monday.DayOfWeek.ShouldBe(DayOfWeek.Monday);
        tuesday.DayOfWeek.ShouldBe(DayOfWeek.Tuesday);

        var source = new FakeReminderSource
        {
            OverdueCredits = [new OverdueCreditCandidate(orderId, "TZ-2026-0013", 15000m, new DateOnly(2026, 12, 10))],
        };

        var mondayOutbox = new OutboxTests.InMemoryOutboxRepository();
        var mondayJob = CreateJob(new FakeTimeProvider(monday), source, mondayOutbox);
        await mondayJob.RunDailyRemindersAsync();

        mondayOutbox.Items
            .Where(x => x.Channel == NotificationChannels.InApp)
            .Select(x => x.UserId)
            .ShouldBe([AccountantId, SmId], ignoreOrder: true);

        var tuesdayOutbox = new OutboxTests.InMemoryOutboxRepository();
        var tuesdayJob = CreateJob(new FakeTimeProvider(tuesday), source, tuesdayOutbox);
        await tuesdayJob.RunDailyRemindersAsync();

        tuesdayOutbox.Items
            .Where(x => x.Channel == NotificationChannels.InApp)
            .Select(x => x.UserId)
            .ShouldBe([AccountantId]);
    }

    private static NotificationJobs CreateJob(
        FakeTimeProvider clock,
        FakeReminderSource source,
        OutboxTests.InMemoryOutboxRepository outbox)
    {
        var dispatcher = new NotificationDispatcher(
            new FakeNotificationDirectory(DefaultUsers()),
            new OutboxTests.InMemoryNotificationRepository(),
            outbox,
            clock);
        return new NotificationJobs(source, dispatcher, new OutboxTests.NoOpUnitOfWork(), clock);
    }

    private sealed class FakeNotificationDirectory(IReadOnlyList<NotificationUserInfo> users) : INotificationDirectory
    {
        public Task<IReadOnlyList<NotificationUserInfo>> ListUsersAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(users);
    }

    private sealed class FakeReminderSource : INotificationReminderSource
    {
        public IReadOnlyList<DeadlineReminderCandidate> OpenOrders { get; init; } = [];

        public IReadOnlyList<PendingDecisionCandidate> PendingDecisions { get; init; } = [];

        public IReadOnlyList<OverdueCreditCandidate> OverdueCredits { get; init; } = [];

        public Task<IReadOnlyList<DeadlineReminderCandidate>> ListOpenOrdersForDeadlineAsync(
            DateOnly today,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(OpenOrders);

        public Task<IReadOnlyList<PendingDecisionCandidate>> ListPendingClientDecisionsAsync(
            DateTimeOffset thresholdUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PendingDecisionCandidate>>(
                PendingDecisions.Where(p => p.SharedAt <= thresholdUtc).ToList());

        public Task<IReadOnlyList<OverdueCreditCandidate>> ListOverdueCreditsAsync(
            DateOnly today,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(OverdueCredits);
    }
}
