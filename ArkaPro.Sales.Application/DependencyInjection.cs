using ArkaPro.Sales.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ArkaPro.Sales.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ModuleGate>();
        services.AddScoped<UnitGuard>();
        services.AddSingleton<SignedLinks>();
        services.AddSingleton<MediaUrls>();
        services.AddScoped<CatalogVersion>();
        services.AddScoped<StoreCache>();
        services.AddScoped<StoreService>();
        services.AddScoped<DesignService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<ShippingService>();
        services.AddScoped<OrdersService>();
        services.AddScoped<ReceivablesService>();
        services.AddScoped<StorefrontService>();
        services.AddScoped<BuyerAuthService>();
        services.AddScoped<PaymentEventsService>();
        services.AddScoped<OutboxProcessor>();
        services.AddScoped<BusinessPurgeService>();
        return services;
    }
}
