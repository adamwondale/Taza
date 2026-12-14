using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Taza.Api.Errors;
using Taza.Domain.Common;

namespace Taza.Api.Auth;

public sealed class TazaAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
{
    public Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult result)
    {
        if (result.Challenged)
        {
            return WriteChallengeAsync(context);
        }

        return result.Forbidden ? WriteForbiddenAsync(context) : next(context);
    }

    internal static Task WriteChallengeAsync(HttpContext context)
    {
        context.Response.Headers.WWWAuthenticate = "Bearer";
        return WriteAsync(context, new DomainError("AUTH_UNAUTHENTICATED", "Authentication is required."));
    }

    internal static Task WriteForbiddenAsync(HttpContext context) =>
        WriteAsync(context, new DomainError("AUTH_FORBIDDEN", "You do not have permission to perform this action."));

    private static Task WriteAsync(HttpContext context, DomainError error)
    {
        var problem = ProblemDetailsMapper.Map(error);
        problem.Instance = context.Request.Path;
        context.Response.StatusCode = problem.Status!.Value;
        return context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: context.RequestAborted);
    }
}
