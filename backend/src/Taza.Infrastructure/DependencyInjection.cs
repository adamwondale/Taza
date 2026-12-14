using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Infrastructure.Auth;
using Taza.Infrastructure.Persistence;

namespace Taza.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? "Host=localhost;Port=5432;Database=taza;Username=taza;Password=taza";

        services.AddDbContext<TazaDbContext>(options =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());

        services.AddDataProtection();
        services.AddIdentityCore<TazaUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<TazaDbContext>()
            .AddDefaultTokenProviders();

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer)
                && !string.IsNullOrWhiteSpace(options.Audience), "JWT issuer and audience are required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.SigningKey)
                && Encoding.UTF8.GetByteCount(options.SigningKey) >= 32, "JWT signing key must be at least 32 UTF-8 bytes.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddSingleton<DummyPassword>();
        services.AddSingleton<AuthSnapshotCache>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<ILoginRateLimiter, LoginRateLimiter>();
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<TazaDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IUserAuthSnapshotStore, UserAuthSnapshotStore>();
        services.AddScoped<IdentitySeedService>();

        return services;
    }
}
