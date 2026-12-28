using ArkaPro.Financial.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ArkaPro.Financial.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ModuleGate>();
        services.AddScoped<UnitGuard>();
        services.AddScoped<FinancialSetup>();
        services.AddScoped<Lookups>();
        services.AddScoped<RegistersService>();
        services.AddScoped<TitlesService>();
        services.AddScoped<MovementsService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<BudgetSyncService>();
        services.AddScoped<BudgetImportService>();
        services.AddScoped<BusinessDataService>();
        return services;
    }
}
