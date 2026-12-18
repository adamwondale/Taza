using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Taza.Api.Errors;
using Taza.Api.Testing;
using Taza.Application.Common.Auth;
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

    private sealed record ClockRequest(string? IsoDate = null, DateTimeOffset? UtcNow = null);
}
