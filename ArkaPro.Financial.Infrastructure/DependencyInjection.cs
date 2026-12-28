using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Application.Services;
using ArkaPro.Financial.Infrastructure.Caching;
using ArkaPro.Financial.Infrastructure.Clients;
using ArkaPro.Financial.Infrastructure.Persistence;
using ArkaPro.Financial.Infrastructure.Security;
using ArkaPro.Financial.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ArkaPro.Financial.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Banco próprio (na VPS: ConnectionStrings__arkapro_financial). Só este serviço tem acesso.</summary>
    public const string ConnectionStringName = "arkapro_financial";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"ConnectionString '{ConnectionStringName}' não configurada (variável ConnectionStrings__{ConnectionStringName}).");

        services.AddDbContext<FinancialDbContext>(o => o.UseNpgsql(WithoutGss(connectionString), n => n.EnableRetryOnFailure(3)));
        services.AddScoped<IFinancialDbContext>(sp => sp.GetRequiredService<FinancialDbContext>());
        services.AddSingleton<ClientRegistry>();

        services.Configure<ModuleOptions>(configuration.GetSection("Module"));
        services.Configure<AuthSettings>(configuration.GetSection("Auth"));

        // Painel (módulo ligado?) e arkapro-api (unidades e clientes), só na rede interna
        services.Configure<ManagerSettings>(configuration.GetSection("Manager"));
        var manager = configuration.GetSection("Manager").Get<ManagerSettings>() ?? new ManagerSettings();
        services.AddHttpClient<IManagerFeatures, ManagerFeatures>(http =>
        {
            if (!string.IsNullOrWhiteSpace(manager.BaseUrl)) http.BaseAddress = new Uri(manager.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(3);
        });
        // Unidades no ArkaPro.Business.Api (App) e clientes no ArkaPro.Customer.Api (Customer): URLs completas por chamada
        services.Configure<AppSettings>(configuration.GetSection("App"));
        services.Configure<CustomerSettings>(configuration.GetSection("Customer"));
        services.AddHttpClient<IAppDirectory, AppDirectory>(http => http.Timeout = TimeSpan.FromSeconds(5));
        // Orçamentos no ArkaPro.Order.Api (importação dos fechados antes do módulo)
        services.Configure<OrderSettings>(configuration.GetSection("Order"));
        services.AddHttpClient<IOrderBudgets, OrderBudgets>(http => http.Timeout = TimeSpan.FromSeconds(15));

        // Cache distribuído (Redis); sem connection string, direto à origem
        services.Configure<RedisSettings>(configuration.GetSection("Redis"));
        var redis = configuration.GetSection("Redis").Get<RedisSettings>() ?? new RedisSettings();
        if (!string.IsNullOrWhiteSpace(redis.ConnectionString))
            services.AddSingleton<RedisCacheStore>();
        else
            services.AddSingleton<NoOpCacheStore>();
        services.AddSingleton<ICacheStore>(sp => (ICacheStore?)sp.GetService<RedisCacheStore>() ?? sp.GetRequiredService<NoOpCacheStore>());
        services.AddSingleton<ICacheStatus>(sp => (ICacheStatus)sp.GetRequiredService<ICacheStore>());

        return services;
    }

    private static string WithoutGss(string connectionString)
    {
        var csb = new NpgsqlConnectionStringBuilder(connectionString);
        if (!connectionString.Contains("GSS Encryption Mode", StringComparison.OrdinalIgnoreCase))
            csb.GssEncryptionMode = GssEncryptionMode.Disable;
        return csb.ConnectionString;
    }
}
