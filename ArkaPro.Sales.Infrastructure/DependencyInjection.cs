using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Application.Services;
using ArkaPro.Sales.Infrastructure.Background;
using ArkaPro.Sales.Infrastructure.Caching;
using ArkaPro.Sales.Infrastructure.Clients;
using ArkaPro.Sales.Infrastructure.Images;
using ArkaPro.Sales.Infrastructure.Notifications;
using ArkaPro.Sales.Infrastructure.Payments;
using ArkaPro.Sales.Infrastructure.Persistence;
using ArkaPro.Sales.Infrastructure.Security;
using ArkaPro.Sales.Infrastructure.Settings;
using ArkaPro.Sales.Infrastructure.Stock;
using ArkaPro.Sales.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ArkaPro.Sales.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Banco próprio (na VPS: ConnectionStrings__arkapro_sales). Só este serviço tem acesso.</summary>
    public const string ConnectionStringName = "arkapro_sales";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool runWorkers = true)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"ConnectionString '{ConnectionStringName}' não configurada (variável ConnectionStrings__{ConnectionStringName}).");

        services.AddDbContext<SalesDbContext>(o => o.UseNpgsql(WithoutGss(connectionString), n => n.EnableRetryOnFailure(3)));
        services.AddScoped<ISalesDbContext>(sp => sp.GetRequiredService<SalesDbContext>());
        services.AddSingleton<ClientRegistry>();

        services.Configure<ModuleOptions>(configuration.GetSection("Module"));
        services.Configure<SalesOptions>(configuration.GetSection("Sales"));
        services.Configure<AuthSettings>(configuration.GetSection("Auth"));

        // Painel (módulo ligado?)
        services.Configure<ManagerSettings>(configuration.GetSection("Manager"));
        var manager = configuration.GetSection("Manager").Get<ManagerSettings>() ?? new ManagerSettings();
        services.AddHttpClient<IManagerFeatures, ManagerFeatures>(http =>
        {
            if (!string.IsNullOrWhiteSpace(manager.BaseUrl)) http.BaseAddress = new Uri(manager.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(3);
        });

        // Empresa, unidades e equipe (ArkaPro.Business.Api)
        services.Configure<AppSettings>(configuration.GetSection("App"));
        services.AddHttpClient<IAppDirectory, AppDirectory>(http => http.Timeout = TimeSpan.FromSeconds(5));

        // Hub de pagamentos
        services.Configure<PaymentSettings>(configuration.GetSection("Payment"));
        var payment = configuration.GetSection("Payment").Get<PaymentSettings>() ?? new PaymentSettings();
        services.AddHttpClient<IPaymentApi, PaymentApiClient>(http =>
        {
            if (!string.IsNullOrWhiteSpace(payment.BaseUrl)) http.BaseAddress = new Uri(payment.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(30);
        });

        // Notificações (e-mail e sino)
        services.Configure<NotificationSettings>(configuration.GetSection("Notification"));
        var notification = configuration.GetSection("Notification").Get<NotificationSettings>() ?? new NotificationSettings();
        services.AddHttpClient<INotificationClient, NotificationApiClient>(http =>
        {
            if (!string.IsNullOrWhiteSpace(notification.BaseUrl)) http.BaseAddress = new Uri(notification.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(15);
        });

        // Fotos: R2 com ServiceUrl; sem, disco local
        services.Configure<StorageSettings>(configuration.GetSection("Storage"));
        var storage = configuration.GetSection("Storage").Get<StorageSettings>() ?? new StorageSettings();
        if (!string.IsNullOrWhiteSpace(storage.ServiceUrl)) services.AddSingleton<IFileStorage, R2FileStorage>();
        else services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();

        // Estoque: sem o módulo, vende sempre
        services.AddScoped<IStockService, NoOpStockService>();

        // Cache distribuído (Redis); sem connection string, direto à origem
        services.Configure<RedisSettings>(configuration.GetSection("Redis"));
        var redis = configuration.GetSection("Redis").Get<RedisSettings>() ?? new RedisSettings();
        if (!string.IsNullOrWhiteSpace(redis.ConnectionString))
            services.AddSingleton<RedisCacheStore>();
        else
            services.AddSingleton<NoOpCacheStore>();
        services.AddSingleton<ICacheStore>(sp => (ICacheStore?)sp.GetService<RedisCacheStore>() ?? sp.GetRequiredService<NoOpCacheStore>());
        services.AddSingleton<ICacheStatus>(sp => (ICacheStatus)sp.GetRequiredService<ICacheStore>());

        if (runWorkers)
        {
            services.AddHostedService<OutboxWorker>();
            services.AddHostedService<PaymentExpiryWorker>();
        }
        return services;
    }

    public static bool UsesLocalStorage(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration.GetSection("Storage").Get<StorageSettings>()?.ServiceUrl);

    private static string WithoutGss(string connectionString)
    {
        var csb = new NpgsqlConnectionStringBuilder(connectionString);
        if (!connectionString.Contains("GSS Encryption Mode", StringComparison.OrdinalIgnoreCase))
            csb.GssEncryptionMode = GssEncryptionMode.Disable;
        return csb.ConnectionString;
    }
}
