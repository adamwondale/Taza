using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Interfaces;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Clients;
using Taza.Application.Features.Import;
using Taza.Application.Features.Items;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Stock;
using Taza.Application.Features.Suppliers;
using Taza.Application.Features.Tickets;
using Taza.Application.Files;
using Taza.Infrastructure.Auth;
using Taza.Infrastructure.Documents;
using Taza.Infrastructure.Notifications;
using Taza.Infrastructure.Persistence;
using Taza.Infrastructure.Persistence.Interceptors;
using Taza.Infrastructure.Persistence.Repositories;
using Taza.Infrastructure.Storage;

namespace Taza.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? "Host=localhost;Port=5432;Database=taza;Username=taza;Password=taza";

        services.AddScoped<AuditSaveChangesInterceptor>(sp =>
        {
            var timeProvider = sp.GetRequiredService<TimeProvider>();
            var httpContextAccessor = sp.GetService<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            return new AuditSaveChangesInterceptor(
                timeProvider,
                () => httpContextAccessor?.HttpContext?.RequestServices.GetService<ICurrentUser>()?.UserId);
        });

        services.AddDbContext<TazaDbContext>((sp, options) =>
            options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));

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
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IItemRepository, ItemRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<NotificationOutboxRepository>();
        services.AddScoped<INotificationOutboxRepository>(p => p.GetRequiredService<NotificationOutboxRepository>());
        services.AddScoped<INotificationDirectory>(p => p.GetRequiredService<NotificationOutboxRepository>());
        services.AddScoped<INotificationReminderSource>(p => p.GetRequiredService<NotificationOutboxRepository>());
        services.AddScoped<ITelegramLinkTokenRepository>(p => p.GetRequiredService<NotificationOutboxRepository>());
        services.Configure<TelegramOptions>(configuration.GetSection(TelegramOptions.SectionName));
        services.AddSingleton<ITelegramBotInfo>(p => p.GetRequiredService<Microsoft.Extensions.Options.IOptions<TelegramOptions>>().Value);
        services.AddScoped<ITelegramSender, TelegramBotSender>();
        services.AddScoped<ISupplierRepository, SupplierRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderLinkRepository, OrderLinkRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddSingleton<IQuotationPdfGenerator, QuotationPdfGenerator>();
        services.AddSingleton<IDeliveryNotePdfGenerator, DeliveryNotePdfGenerator>();
        services.AddSingleton<IXlsxReportExporter, XlsxReportExporter>();
        services.AddSingleton<IPdfReportExporter, PdfReportExporter>();
        services.AddScoped<IImportSpreadsheetReader, ClosedXmlImportReader>();
        services.AddScoped<IMaterialRepository, MaterialRepository>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<IOrderYearSequence, PostgresOrderYearSequence>();
        services.AddScoped<IOrderNumberGenerator, OrderNumberGenerator>();
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddSingleton<IFileStore, MinioFileStore>();
        services.AddSingleton<IThumbnailGenerator, ThumbnailGenerator>();
        services.AddScoped<IFileRepository, FileRepository>();
        services.AddScoped<MasterDataSeedService>();
        services.AddScoped<IdentitySeedService>();

        return services;
    }
}
