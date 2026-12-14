using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Taza.Application.Features.Auth;
using Taza.Application.Features.Profile;
using Taza.Application.Features.Users;

namespace Taza.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<ListUsersHandler>();
        services.AddScoped<CreateUserHandler>();
        services.AddScoped<UpdateUserHandler>();
        services.AddScoped<DeactivateUserHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<UserAdminMutations>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<UpdateMeHandler>();
        return services;
    }
}
