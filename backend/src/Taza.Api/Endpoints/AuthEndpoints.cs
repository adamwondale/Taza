using System.Globalization;
using Taza.Api.Auth;
using Taza.Api.Errors;
using Taza.Application.Features.Auth;

namespace Taza.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").AllowAnonymous();

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .Produces<AuthResponseDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("RefreshSession")
            .Produces<AuthResponseDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .Produces(StatusCodes.Status204NoContent);

        return endpoints;
    }

    private static async Task<IResult> LoginAsync(
        LoginCommand command,
        LoginHandler handler,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var result = await handler.HandleAsync(command, cancellationToken);
        if (result.IsSuccess)
        {
            return WriteSession(context, result.Value);
        }

        if (result.Error!.Code == "AUTH_RATE_LIMITED")
        {
            var retryAfter = await handler.TryGetRetryAfterSecondsAsync(command.UserName, cancellationToken);
            context.Response.Headers.RetryAfter =
                (retryAfter ?? 1).ToString(CultureInfo.InvariantCulture);
        }

        return ProblemDetailsMapper.ToResult(result.Error);
    }

    private static async Task<IResult> RefreshAsync(
        RefreshHandler handler,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var result = await handler.HandleAsync(new RefreshCommand(CookieHelper.Read(context)), cancellationToken);
        return result.IsSuccess ? WriteSession(context, result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> LogoutAsync(
        LogoutHandler handler,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var result = await handler.HandleAsync(new LogoutCommand(CookieHelper.Read(context)), cancellationToken);
        if (!result.IsSuccess)
        {
            return ProblemDetailsMapper.ToResult(result.Error!);
        }

        CookieHelper.Clear(context);
        return Results.NoContent();
    }

    private static IResult WriteSession(HttpContext context, LoginResult session)
    {
        CookieHelper.Set(context, session.RefreshToken, session.RefreshExpiresAt);
        return Results.Ok(session.Response);
    }
}
