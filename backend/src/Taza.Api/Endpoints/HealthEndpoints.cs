using Taza.Api.Errors;
using Taza.Domain.Common;
using Taza.Infrastructure.Persistence;

namespace Taza.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/health").AllowAnonymous();

        group.MapGet("/", () =>
        {
            var version = typeof(HealthEndpoints).Assembly.GetName().Version?.ToString() ?? "1.0.0";
            return Results.Ok(new HealthResponse("ok", version));
        })
        .WithName("GetHealth")
        .Produces<HealthResponse>(StatusCodes.Status200OK);

        group.MapGet("/ready", async (TazaDbContext db, CancellationToken ct) =>
        {
            var canConnect = await db.Database.CanConnectAsync(ct);
            if (!canConnect)
            {
                var problem = ProblemDetailsMapper.Map(
                    new DomainError("SERVICE_UNAVAILABLE", "Database is not ready."));

                return Results.Json(
                    problem,
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    contentType: "application/problem+json");
            }

            return Results.Ok(new HealthReadyResponse("ready"));
        })
        .WithName("GetHealthReady")
        .Produces<HealthReadyResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }

    public sealed record HealthResponse(string Status, string Version);

    public sealed record HealthReadyResponse(string Status);
}
