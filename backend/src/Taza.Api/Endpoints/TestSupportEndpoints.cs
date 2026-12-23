using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Taza.Api.Errors;
using Taza.Api.Testing;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Notifications;
using Taza.Domain.Common;
using Taza.Infrastructure.Auth;
using Taza.Infrastructure.Persistence;

namespace Taza.Api.Endpoints;

public static class TestSupportEndpoints
{
    public static IEndpointRouteBuilder MapTestSupportEndpoints(
        this IEndpointRouteBuilder endpoints,
        IHostEnvironment environment)
    {
        if (!environment.IsEnvironment("Testing"))
        {
            return endpoints;
        }

        var group = endpoints.MapGroup("/api/test")
            .ExcludeFromDescription()
            .AllowAnonymous();

        group.MapPost("/reset", ResetAsync);
        group.MapPost("/seed/{scenario}", SeedAsync);
        group.MapPost("/clock", SetClock);
        group.MapPost("/jobs/{name}", RunJobAsync);
        group.MapGet("/outbox", ListOutboxAsync);

        return endpoints;
    }

    private static async Task<IResult> ResetAsync(
        [FromServices] IdentitySeedService seeds,
        [FromServices] ILoginRateLimiter rateLimiter,
        [FromServices] MutableTimeProvider clock,
        CancellationToken cancellationToken)
    {
        await seeds.ResetAsync(cancellationToken);
        rateLimiter.ClearAll();
        clock.Reset();
        return Results.NoContent();
    }

    private static async Task<IResult> SeedAsync(
        string scenario,
        [FromServices] MasterDataSeedService masterData,
        CancellationToken cancellationToken)
    {
        var result = await masterData.SeedScenarioAsync(scenario, cancellationToken);
        return result is not null
            ? Results.Ok(result)
            : ProblemDetailsMapper.ToResult(new DomainError("NOT_FOUND", $"Unknown seed scenario '{scenario}'."));
    }

    private static IResult SetClock(ClockRequest input, [FromServices] MutableTimeProvider clock)
    {
        if (input.IsoDate is not null && input.UtcNow is null
            && DateOnly.TryParseExact(input.IsoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            clock.SetUtcNow(new DateTimeOffset(date.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero));
        }
        else if (input.IsoDate is null && input.UtcNow is { } utcNow)
        {
            clock.SetUtcNow(utcNow);
        }
        else
        {
            return ProblemDetailsMapper.ToResult(new DomainError("VALIDATION_FAILED", "Provide an ISO date or a UTC timestamp."));
        }

        return Results.Ok(new { ServerToday = clock.GetAddisAbabaToday() });
    }

    private static async Task<IResult> RunJobAsync(
        string name,
        [FromServices] NotificationJobs jobs,
        [FromServices] NotificationOutboxProcessor outboxProcessor,
        CancellationToken cancellationToken)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "reminders":
                var reminderResult = await jobs.RunDailyRemindersAsync(cancellationToken);
                var processResult = await outboxProcessor.ProcessDueAsync(batchSize: 500, cancellationToken);
                return Results.Ok(new { job = "reminders", reminders = reminderResult, outbox = processResult });
            case "outbox":
                var outboxResult = await outboxProcessor.ProcessDueAsync(batchSize: 500, cancellationToken);
                return Results.Ok(new { job = "outbox", outbox = outboxResult });
            default:
                return ProblemDetailsMapper.ToResult(new DomainError("NOT_FOUND", $"Unknown job '{name}'."));
        }
    }

    private static async Task<IResult> ListOutboxAsync(
        [FromServices] INotificationOutboxRepository outbox,
        CancellationToken cancellationToken,
        string? channel = null,
        Guid? userId = null,
        string? eventType = null)
    {
        var items = await outbox.ListAllForTestingAsync(channel, userId, eventType, cancellationToken);
        return Results.Ok(items.Select(x => new
        {
            x.Id,
            x.UserId,
            x.EventType,
            x.Channel,
            x.Title,
            x.Body,
            x.EntityType,
            x.EntityId,
            x.DedupeKey,
            x.TelegramChatId,
            x.Status,
            x.AttemptCount,
            x.NextAttemptAt,
            x.LastError,
            x.CreatedAt,
            x.DeliveredAt,
        }));
    }

    private sealed record ClockRequest(string? IsoDate = null, DateTimeOffset? UtcNow = null);
}
