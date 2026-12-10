using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog;
using Taza.Api.Endpoints;
using Taza.Api.Errors;
using Taza.Api.Middleware;
using Taza.Api.Serialization;
using Taza.Application;
using Taza.Application.Common.Auth;
using Taza.Domain.Common;
using Taza.Infrastructure;
using Taza.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(serviceProvider =>
    new PriceFieldJsonTypeInfoModifier(() =>
        serviceProvider
            .GetRequiredService<IHttpContextAccessor>()
            .HttpContext?
            .RequestServices
            .GetService<ICurrentUser>()));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddOpenApi(options =>
    options.AddSchemaTransformer<PriceFieldOpenApiSchemaTransformer>());
builder.Services.AddProblemDetails();

builder.Services.AddOptions<JsonOptions>()
    .Configure<PriceFieldJsonTypeInfoModifier>((options, modifier) =>
    {
        options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.SerializerOptions.TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { modifier.Modify },
        };
    });

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseStatusCodePages(async statusCodeContext =>
{
    var httpContext = statusCodeContext.HttpContext;
    if (!httpContext.Request.Path.StartsWithSegments("/api")
        || httpContext.Response.HasStarted
        || httpContext.Response.StatusCode != StatusCodes.Status404NotFound)
    {
        return;
    }

    var problem = ProblemDetailsMapper.Map(
        new DomainError("NOT_FOUND", "The requested resource was not found."));
    problem.Instance = httpContext.Request.Path;

    await httpContext.Response.WriteAsJsonAsync(
        problem,
        options: null,
        contentType: "application/problem+json",
        cancellationToken: httpContext.RequestAborted);
});

if (builder.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    const int maxAttempts = 5;
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TazaDbContext>();
            await db.Database.MigrateAsync();
            break;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            app.Logger.LogWarning(
                ex,
                "Database migration attempt {Attempt} of {MaxAttempts} failed. Retrying in 2s...",
                attempt,
                maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}

app.MapOpenApi("/openapi/v1.json");
app.MapHealthEndpoints();
app.MapTestSupportEndpoints(app.Environment);

app.Run();

public partial class Program;
