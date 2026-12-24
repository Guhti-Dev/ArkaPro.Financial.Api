using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ArkaPro.Financial.Infrastructure.Persistence;

/// <summary>Usado pelo `dotnet ef` (migrations): lê a connection string do projeto Api.</summary>
public class FinancialDbContextFactory : IDesignTimeDbContextFactory<FinancialDbContext>
{
    public FinancialDbContext CreateDbContext(string[] args)
    {
        var basePath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "../ArkaPro.Financial.Api"));
        var config = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = config.GetConnectionString(DependencyInjection.ConnectionStringName)
            ?? throw new InvalidOperationException($"ConnectionString '{DependencyInjection.ConnectionStringName}' não encontrada.");
        return new FinancialDbContext(new DbContextOptionsBuilder<FinancialDbContext>().UseNpgsql(connectionString).Options);
    }
}
