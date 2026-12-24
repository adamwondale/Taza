using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog;
using Taza.Api.Auth;
using Taza.Api.Endpoints;
using Taza.Api.Errors;
using Taza.Api.Hubs;
using Taza.Api.Middleware;
using Taza.Api.Serialization;
using Taza.Api.Testing;
using Taza.Application;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Notifications;
using Taza.Application.Files;
using Taza.Domain.Common;
using Taza.Infrastructure;
using Taza.Infrastructure.Auth;
using Taza.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

const long maxUploadBytes = 250L * 1024 * 1024;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxUploadBytes);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxUploadBytes);

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

if (builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddSingleton<MutableTimeProvider>();
    builder.Services.AddSingleton<TimeProvider>(services => services.GetRequiredService<MutableTimeProvider>());
}
else
{
    builder.Services.TryAddSingleton(TimeProvider.System);
}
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
builder.Services.AddSignalR();
builder.Services.AddSingleton<INotificationPusher, SignalRNotificationPusher>();
if (!builder.Environment.IsEnvironment("Testing") && builder.Configuration.GetValue("Hangfire:Enabled", true))
{
    var hangfireConnectionString = builder.Configuration.GetConnectionString("Default")
        ?? "Host=localhost;Port=5432;Database=taza;Username=taza;Password=taza";
    builder.Services.AddHangfire(config => config
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(hangfireConnectionString)));
    builder.Services.AddHangfireServer();
}
builder.Services.AddTazaAuth();
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowCredentials()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});
if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.PostConfigure<JwtOptions>(options =>
    {
        if (string.IsNullOrEmpty(options.SigningKey))
        {
            options.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        }
    });
}
builder.Services.AddOpenApi(options =>
    options.AddSchemaTransformer<PriceFieldOpenApiSchemaTransformer>());
builder.Services.AddProblemDetails();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

builder.Services.AddOptions<JsonOptions>()
    .Configure<PriceFieldJsonTypeInfoModifier>((options, modifier) =>
    {
        options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.SerializerOptions.RespectRequiredConstructorParameters = true;
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.SerializerOptions.TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers = { modifier.Modify },
        };
    });

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
var enableHsts = builder.Configuration.GetValue(
    "Security:EnableHsts",
    !app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"));
app.UseMiddleware<SecurityHeadersMiddleware>(enableHsts);

app.UseStatusCodePages(async statusCodeContext =>
{
    var httpContext = statusCodeContext.HttpContext;
    if (!httpContext.Request.Path.StartsWithSegments("/api")
        || httpContext.Response.HasStarted)
    {
        return;
    }

    var error = httpContext.Response.StatusCode switch
    {
        StatusCodes.Status404NotFound => new DomainError("NOT_FOUND", "The requested resource was not found."),
        StatusCodes.Status400BadRequest => new DomainError("VALIDATION_FAILED", "The request body or parameters are invalid."),
        _ => null
    };
    if (error is null)
    {
        return;
    }

    var problem = ProblemDetailsMapper.Map(error);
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
            await scope.ServiceProvider.GetRequiredService<MasterDataSeedService>().EnsureStoresAsync(CancellationToken.None);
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

    if (app.Environment.IsEnvironment("Testing")
        || (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Auth:SeedDemoUsers")))
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentitySeedService>().SeedAsync(CancellationToken.None);
    }

    try
    {
        await using var storageScope = app.Services.CreateAsyncScope();
        await storageScope.ServiceProvider.GetRequiredService<IFileStore>().EnsureBucketAsync(CancellationToken.None);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Storage bucket initialization skipped during startup.");
    }
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi("/openapi/v1.json");
app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapUsersEndpoints();
app.MapClientsEndpoints();
app.MapItemsEndpoints();
app.MapSuppliersEndpoints();
app.MapOrdersEndpoints();
app.MapMaterialsEndpoints();
app.MapTicketsEndpoints();
app.MapFilesEndpoints();
app.MapImportEndpoints();
app.MapStockEndpoints();
app.MapBillingEndpoints();
app.MapNotificationsEndpoints();
app.MapAuditEndpoints();
app.MapDashboardsEndpoints();
app.MapReportsEndpoints();
app.MapTelegramWebhookEndpoints();
app.MapHub<NotificationHub>("/hubs/notifications");
app.MapDesignQueueEndpoints();
app.MapProfileEndpoints();
app.MapTestSupportEndpoints(app.Environment);

if (!app.Environment.IsEnvironment("Testing") && builder.Configuration.GetValue("Hangfire:Enabled", true))
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = [new SecondManagerHangfireAuthFilter()],
    });

    TimeZoneInfo eatZone;
    try
    {
        eatZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa");
    }
    catch (TimeZoneNotFoundException)
    {
        eatZone = TimeZoneInfo.CreateCustomTimeZone("EAT", TimeSpan.FromHours(3), "East Africa Time", "EAT");
    }

    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    recurringJobs.AddOrUpdate<NotificationJobs>(
        "daily-reminders",
        job => job.RunDailyRemindersAsync(CancellationToken.None),
        "0 8 * * *",
        new RecurringJobOptions { TimeZone = eatZone });
    recurringJobs.AddOrUpdate<NotificationOutboxProcessor>(
        "notification-outbox",
        processor => processor.ProcessDueAsync(100, CancellationToken.None),
        "* * * * *");
}

app.Run();

public partial class Program;
