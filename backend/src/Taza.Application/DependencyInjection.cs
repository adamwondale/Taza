using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Taza.Application.Features.Auth;
using Taza.Application.Features.Clients;
using Taza.Application.Features.Files;
using Taza.Application.Features.Items;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Profile;
using Taza.Application.Features.Stock;
using Taza.Application.Features.Suppliers;
using Taza.Application.Features.Users;
using Taza.Domain.Orders;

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
        services.AddScoped<DuplicateClientChecker>();
        services.AddScoped<CreateClientHandler>();
        services.AddScoped<UpdateClientHandler>();
        services.AddScoped<ListClientsHandler>();
        services.AddScoped<GetClientHandler>();
        services.AddScoped<CheckDuplicateClientHandler>();
        services.AddScoped<CreateItemHandler>();
        services.AddScoped<UpdateItemHandler>();
        services.AddScoped<SetItemLocationsHandler>();
        services.AddScoped<ListItemsHandler>();
        services.AddScoped<GetItemHandler>();
        services.AddScoped<ListLocationsHandler>();
        services.AddScoped<CreateSupplierHandler>();
        services.AddScoped<ListSuppliersHandler>();
        services.AddScoped<CreateOrderHandler>();
        services.AddScoped<UpdateOrderHandler>();
        services.AddScoped<ListOrdersHandler>();
        services.AddScoped<GetOrderHandler>();
        services.AddScoped<HoldOrderHandler>();
        services.AddScoped<ResumeOrderHandler>();
        services.AddScoped<CancelOrderHandler>();
        services.AddScoped<DuplicateOrderHandler>();
        services.AddScoped<StartDesignHandler>();
        services.AddScoped<UploadProofHandler>();
        services.AddScoped<MarkProofSharedHandler>();
        services.AddScoped<LogDesignDecisionHandler>();
        services.AddScoped<SelfAssignOrderHandler>();
        services.AddScoped<ListDesignQueueHandler>();
        services.AddScoped<UploadFileHandler>();
        services.AddScoped<GetFileHandler>();
        services.AddScoped<GetFileThumbnailHandler>();
        services.AddScoped<ListStockBalancesHandler>();
        services.AddScoped<StockInHandler>();
        services.AddScoped<ListStockMovementsHandler>();
        services.AddScoped<CreateDamageRequestHandler>();
        services.AddScoped<DecideDamageRequestHandler>();
        services.AddScoped<ListDamageRequestsHandler>();
        services.AddScoped<CreateTransferHandler>();
        services.AddScoped<ReceiveTransferHandler>();
        services.AddScoped<ListTransfersHandler>();
        services.AddScoped<SubmitStockCountHandler>();
        services.AddScoped<GetStockCountHandler>();
        services.AddScoped<ListNotificationsHandler>();
        services.AddScoped<MarkNotificationReadHandler>();
        services.AddScoped<MaterialAllocator>();
        services.AddScoped<GetOrderMaterialsHandler>();
        services.AddScoped<ReplaceOrderMaterialsHandler>();
        services.AddScoped<RecordClientMaterialReceiptHandler>();
        services.AddSingleton<IDepositPolicy, DefaultDepositPolicy>();
        return services;
    }
}
