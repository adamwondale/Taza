using Taza.Api.Errors;
using Taza.Domain.Common;

namespace Taza.Api.Middleware;

public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (context.Request.Path.StartsWithSegments("/api") && !context.Response.HasStarted)
        {
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);

            var detail = environment.IsDevelopment() || environment.IsEnvironment("Testing")
                ? ex.Message
                : "An unexpected error occurred.";

            var problem = ProblemDetailsMapper.Map(new DomainError("INTERNAL_ERROR", detail));
            problem.Status = StatusCodes.Status500InternalServerError;
            problem.Instance = context.Request.Path;

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: context.RequestAborted);
        }
    }
}
