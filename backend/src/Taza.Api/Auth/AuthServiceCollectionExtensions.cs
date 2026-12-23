using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Taza.Application.Common.Auth;
using Taza.Domain.Users;
using Taza.Infrastructure.Auth;

namespace Taza.Api.Auth;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddTazaAuth(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((bearer, configuredJwt, timeProvider) =>
            {
                var jwt = configuredJwt.Value;
                bearer.MapInboundClaims = false;
                bearer.IncludeErrorDetails = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.Zero,
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = timeProvider.GetUtcNow().UtcDateTime;
                        return expires > now && (!notBefore.HasValue || notBefore <= now);
                    }
                };
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = ValidateSnapshotAsync,
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        return TazaAuthorizationMiddlewareResultHandler.WriteChallengeAsync(context.HttpContext);
                    },
                    OnForbidden = context =>
                        TazaAuthorizationMiddlewareResultHandler.WriteForbiddenAsync(context.HttpContext)
                };
            });

        services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.All)
            {
                var roles = PermissionMatrix.RolesWith(permission);
                options.AddPolicy(permission, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context => context.Resource is HttpContext http
                        && CurrentUserHttpAdapter.GetSnapshot(http) is { } snapshot
                        && roles.Contains(snapshot.Role)));
            }
        });
        services.AddScoped<ICurrentUser, CurrentUserHttpAdapter>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, TazaAuthorizationMiddlewareResultHandler>();
        return services;
    }

    private static async Task ValidateSnapshotAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var stamp = principal?.FindFirst(JwtTokenService.SecurityStampClaim)?.Value;
        if (!Guid.TryParse(principal?.FindFirst("sub")?.Value, out var userId) || string.IsNullOrEmpty(stamp))
        {
            context.Fail("Missing access token identity.");
            return;
        }

        var store = context.HttpContext.RequestServices.GetRequiredService<IUserAuthSnapshotStore>();
        var snapshot = await store.GetAsync(userId, context.HttpContext.RequestAborted);
        if (snapshot is null || !snapshot.IsActive
            || !Enum.IsDefined(snapshot.Role) || !FloorRules.IsValidFloor(snapshot.Role, snapshot.Floor)
            || !string.Equals(stamp, snapshot.SecurityStamp, StringComparison.Ordinal))
        {
            context.Fail("Invalid access token identity.");
            return;
        }

        CurrentUserHttpAdapter.SetSnapshot(context.HttpContext, snapshot);
    }
}
