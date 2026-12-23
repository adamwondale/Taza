using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Notifications;
using Taza.Domain.Notifications;

namespace Taza.Application.Tests.Features.Notifications;

[Trait("Phase", "P11")]
public sealed class OutboxTests
{
    [Fact]
    public async Task TelegramFailure_RetriesAndKeepsInAppRecord()
    {
        var now = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.FromHours(3));
        var clock = new FakeTimeProvider(now);
        var userId = Guid.CreateVersion7();
        var orderId = Guid.CreateVersion7();

        var outboxRepo = new InMemoryOutboxRepository();
        var notificationRepo = new InMemoryNotificationRepository();
        var pusher = new RecordingNotificationPusher();
        var telegram = new FlakyTelegramSender(failuresBeforeSuccess: 1);
        var uow = new NoOpUnitOfWork();

        var inAppEntry = NotificationOutbox.Create(
            userId,
            NotificationTypes.ProductionCompleted,
            NotificationChannels.InApp,
            "Production completed",
            $"Production completed for TZ-2026-0001. /orders/{orderId}",
            "Order",
            orderId,
            now,
            dedupeKey: $"prod:{orderId}:in_app:{userId}");

        var telegramEntry = NotificationOutbox.Create(
            userId,
            NotificationTypes.ProductionCompleted,
            NotificationChannels.Telegram,
            "Production completed",
            $"Production completed\nProduction completed for TZ-2026-0001. /orders/{orderId}",
            "Order",
            orderId,
            now,
            dedupeKey: $"prod:{orderId}:telegram:{userId}",
            telegramChatId: 123456789L);

        await outboxRepo.AddRangeAsync([inAppEntry, telegramEntry]);

        var processor = new NotificationOutboxProcessor(
            outboxRepo,
            notificationRepo,
            pusher,
            telegram,
            uow,
            clock);

        var firstRun = await processor.ProcessDueAsync();

        firstRun.Delivered.ShouldBe(1);
        firstRun.Retried.ShouldBe(1);
        notificationRepo.Items.Count.ShouldBe(1);
        notificationRepo.Items[0].UserId.ShouldBe(userId);
        notificationRepo.Items[0].Title.ShouldBe("Production completed");
        pusher.Pushed.Count.ShouldBe(1);
        pusher.Pushed[0].UserId.ShouldBe(userId);
        pusher.Pushed[0].Payload.Title.ShouldBe("Production completed");

        inAppEntry.Status.ShouldBe(OutboxStatus.Delivered);
        telegramEntry.Status.ShouldBe(OutboxStatus.Pending);
        telegramEntry.AttemptCount.ShouldBe(1);
        telegramEntry.NextAttemptAt.ShouldBeGreaterThan(now);
        telegramEntry.LastError.ShouldNotBeNullOrWhiteSpace();

        // Advance past backoff and retry
        clock.SetUtcNow(telegramEntry.NextAttemptAt.AddSeconds(1));
        var secondRun = await processor.ProcessDueAsync();

        secondRun.Delivered.ShouldBe(1);
        secondRun.Retried.ShouldBe(0);
        telegramEntry.Status.ShouldBe(OutboxStatus.Delivered);
        telegram.Sent.Count.ShouldBe(1);
        telegram.Sent[0].ChatId.ShouldBe(123456789L);
        notificationRepo.Items.Count.ShouldBe(1);
    }

    internal sealed class InMemoryOutboxRepository : INotificationOutboxRepository
    {
        public List<NotificationOutbox> Items { get; } = [];

        public Task AddRangeAsync(
            IEnumerable<NotificationOutbox> entries,
            CancellationToken cancellationToken = default)
        {
            Items.AddRange(entries);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NotificationOutbox>> ListDueAsync(
            DateTimeOffset now,
            int batchSize,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<NotificationOutbox> due = Items
                .Where(x => x.Status == OutboxStatus.Pending && x.NextAttemptAt <= now)
                .OrderBy(x => x.NextAttemptAt)
                .Take(batchSize)
                .ToList();
            return Task.FromResult(due);
        }

        public Task<bool> ExistsByDedupeKeyAsync(
            string dedupeKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Any(x => x.DedupeKey == dedupeKey));

        public Task<IReadOnlyList<NotificationOutbox>> ListAllForTestingAsync(
            string? channel = null,
            Guid? userId = null,
            string? eventType = null,
            CancellationToken cancellationToken = default)
        {
            var query = Items.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(channel))
            {
                query = query.Where(x => string.Equals(x.Channel, channel, StringComparison.OrdinalIgnoreCase));
            }

            if (userId is { } uid)
            {
                query = query.Where(x => x.UserId == uid);
            }

            if (!string.IsNullOrWhiteSpace(eventType))
            {
                query = query.Where(x => string.Equals(x.EventType, eventType, StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<NotificationOutbox> result = query.ToList();
            return Task.FromResult(result);
        }
    }

    internal sealed class InMemoryNotificationRepository : INotificationRepository
    {
        public List<Notification> Items { get; } = [];

        public Task AddRangeAsync(
            IEnumerable<Notification> notifications,
            CancellationToken cancellationToken = default)
        {
            Items.AddRange(notifications);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Notification>> ListForUserAsync(
            Guid userId,
            bool unreadOnly,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Notification> result = Items
                .Where(x => x.UserId == userId && (!unreadOnly || !x.IsRead))
                .ToList();
            return Task.FromResult(result);
        }

        public Task<Notification?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(x => x.Id == id));

        public Task<int> MarkAllReadForUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var count = 0;
            foreach (var item in Items.Where(x => x.UserId == userId && !x.IsRead))
            {
                item.MarkRead();
                count++;
            }

            return Task.FromResult(count);
        }

        public Task<IReadOnlyList<Guid>> GetAlertRecipientIdsAsync(int locationFloor, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetManagerRecipientIdsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetProductionCompletedRecipientIdsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetChequeBouncedRecipientIdsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
    }

    internal sealed class RecordingNotificationPusher : INotificationPusher
    {
        public List<(Guid UserId, NotificationPushDto Payload)> Pushed { get; } = [];

        public Task PushAsync(Guid userId, NotificationPushDto payload, CancellationToken cancellationToken = default)
        {
            Pushed.Add((userId, payload));
            return Task.CompletedTask;
        }
    }

    internal sealed class FlakyTelegramSender(int failuresBeforeSuccess) : ITelegramSender
    {
        private int _attempts;

        public List<(long ChatId, string Text)> Sent { get; } = [];

        public Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default)
        {
            _attempts++;
            if (_attempts <= failuresBeforeSuccess)
            {
                throw new InvalidOperationException("Simulated Telegram timeout.");
            }

            Sent.Add((chatId, text));
            return Task.CompletedTask;
        }
    }

    internal sealed class NoOpUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<T> WithTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default) =>
            operation(cancellationToken);
    }
}
