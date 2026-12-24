using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Infrastructure.Persistence;

/// <summary>Banco próprio do Financeiro (ARKAPRO_FINANCIAL). Nenhum outro componente acessa.</summary>
public class FinancialDbContext : DbContext, IFinancialDbContext
{
    public FinancialDbContext(DbContextOptions<FinancialDbContext> options) : base(options) { }

    public DbSet<FinancialAccount> Accounts => Set<FinancialAccount>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Counterparty> Counterparties => Set<Counterparty>();
    public DbSet<Title> Titles => Set<Title>();
    public DbSet<Installment> Installments => Set<Installment>();
    public DbSet<TitleItem> TitleItems => Set<TitleItem>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<MovementAllocation> MovementAllocations => Set<MovementAllocation>();
    public DbSet<ModuleState> ModuleStates => Set<ModuleState>();

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is not null) return await work(cancellationToken);
        var strategy = Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async ct =>
        {
            if (attempt++ > 0) ChangeTracker.Clear();   // nova tentativa começa do zero
            await using var tx = await Database.BeginTransactionAsync(ct);
            var result = await work(ct);
            await tx.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinancialDbContext).Assembly);
        // Ids criados no domínio (Guid.NewGuid): parcela nova num título existente entra como INSERT
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var key in entity.FindPrimaryKey()!.Properties.Where(p => p.ClrType == typeof(Guid)))
                key.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
        // Nomes pt-BR por último: as configurações definem estrutura, aqui só os nomes
        DatabaseNames.Apply(modelBuilder);
    }
}
