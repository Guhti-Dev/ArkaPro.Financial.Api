using ArkaPro.Financial.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Application.Interfaces;

public interface IFinancialDbContext
{
    DbSet<FinancialAccount> Accounts { get; }
    DbSet<Category> Categories { get; }
    DbSet<Counterparty> Counterparties { get; }
    DbSet<Title> Titles { get; }
    DbSet<Installment> Installments { get; }
    DbSet<TitleItem> TitleItems { get; }
    DbSet<Movement> Movements { get; }
    DbSet<MovementAllocation> MovementAllocations { get; }
    DbSet<ModuleState> ModuleStates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Roda <paramref name="work"/> numa transação (com a estratégia de nova tentativa do Npgsql).</summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);
}

/// <summary>Cache distribuído (Redis), fail-open: com erro ou sem Redis, a leitura vai direto à origem.</summary>
public interface ICacheStore
{
    Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan ttl, CancellationToken cancellationToken = default);

    /// <summary>Igual, mas só guarda quando <paramref name="shouldCache"/> aprovar.</summary>
    Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan ttl, Func<T, bool> shouldCache, CancellationToken cancellationToken = default);

    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>Estado do cache para o /health/details.</summary>
public interface ICacheStatus
{
    bool Enabled { get; }
    bool Available { get; }
    object Stats { get; }
}

/// <summary>Painel de gerenciamento: recursos ligados para a empresa.</summary>
public interface IManagerFeatures
{
    /// <summary>Se o painel não está configurado.</summary>
    bool Configured { get; }

    /// <summary>Chaves ligadas para a empresa; null = painel não respondeu.</summary>
    Task<IReadOnlyList<string>?> GetEnabledAsync(Guid businessId, CancellationToken cancellationToken = default);
}

/// <summary>Cliente do app (arkapro-api), para guardar nome e contato junto do título.</summary>
public sealed record AppClient(Guid Id, string Name, string? Document, string? Email, string? Phone);

/// <summary>Orçamentos do ArkaPro.Order.Api, para importar os fechados antes do módulo Financeiro.</summary>
public interface IOrderBudgets
{
    /// <summary>PublicIds dos orçamentos fechados (aprovados, em execução, concluídos) da empresa.</summary>
    Task<IReadOnlyList<Guid>> GetClosedAsync(Guid businessId, CancellationToken cancellationToken = default);

    /// <summary>Pede ao Order o reenvio destes orçamentos (pela fila de lá). Devolve quantos entraram.</summary>
    Task<int> ResyncAsync(Guid businessId, IReadOnlyCollection<Guid> publicIds, CancellationToken cancellationToken = default);
}

/// <summary>O que o Financeiro precisa saber do arkapro-api (empresa, unidades e clientes).</summary>
public interface IAppDirectory
{
    /// <summary>Unidades operacionais da empresa. Lança ServiceUnavailable se o app não responder.</summary>
    Task<IReadOnlyList<Guid>> GetOperationalUnitsAsync(Guid businessId, CancellationToken cancellationToken = default);

    /// <summary>Cliente da empresa; null = não existe ou é de outra empresa.</summary>
    Task<AppClient?> GetClientAsync(Guid businessId, Guid clientId, CancellationToken cancellationToken = default);
}
