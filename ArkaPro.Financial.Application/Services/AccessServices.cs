using System.Collections.Concurrent;
using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using ArkaPro.Financial.Domain.Entities;
using ArkaPro.Financial.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Financial.Application.Services;

public sealed class ModuleOptions
{
    /// <summary>Chave do módulo no painel (recurso do tipo Módulo).</summary>
    public string Key { get; set; } = "module.financial";

    /// <summary>Sem painel configurado: liga (só para rodar local; em produção fica false).</summary>
    public bool AllowWithoutManager { get; set; }
}

/// <summary>
/// Módulo Financeiro ligado para a empresa? Pergunta ao painel (15 s no Redis) e guarda a resposta
/// no banco. Painel fora: vale o último valor conhecido; sem nenhum, bloqueado (decisão do produto).
/// Desligado: bloqueia as telas e o recebimento dos orçamentos do Order (nada é gravado).
/// </summary>
public sealed class ModuleGate
{
    // Curto: uma exceção do módulo no painel vale aqui em até 15 s (o painel tem cache próprio)
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(15);

    private readonly IManagerFeatures _manager;
    private readonly ICacheStore _cache;
    private readonly IFinancialDbContext _db;
    private readonly ModuleOptions _options;
    private readonly ILogger<ModuleGate> _logger;

    public ModuleGate(IManagerFeatures manager, ICacheStore cache, IFinancialDbContext db, IOptions<ModuleOptions> options, ILogger<ModuleGate> logger)
    {
        _manager = manager;
        _cache   = cache;
        _db      = db;
        _options = options.Value;
        _logger  = logger;
    }

    public async Task<bool> IsEnabledAsync(Guid businessId, CancellationToken ct = default)
    {
        if (!_manager.Configured) return _options.AllowWithoutManager;

        var key = $"v1:module:{businessId}";
        var cached = await _cache.GetAsync<CachedModule>(key, ct);
        if (cached is not null) return cached.Enabled;

        var features = await _manager.GetEnabledAsync(businessId, ct);
        var state = await _db.ModuleStates.FirstOrDefaultAsync(s => s.BusinessId == businessId, ct);
        if (features is null)
        {
            _logger.LogWarning("Painel não respondeu; módulo da empresa {BusinessId} pelo último valor conhecido ({Value}).", businessId, state?.Enabled.ToString() ?? "nenhum: bloqueado");
            return state?.Enabled ?? false;
        }

        var enabled = features.Contains(_options.Key, StringComparer.OrdinalIgnoreCase);
        if (state is null) _db.ModuleStates.Add(ModuleState.Create(businessId, enabled));
        else if (state.Enabled != enabled || state.CheckedAt < DateTime.UtcNow.AddHours(-1)) state.Set(enabled);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { /* outra requisição gravou ao mesmo tempo: o valor é o mesmo */ }
        await _cache.SetAsync(key, new CachedModule(enabled), Ttl, ct);
        return enabled;
    }

    public async Task EnsureEnabledAsync(Guid businessId, CancellationToken ct = default)
    {
        if (!await IsEnabledAsync(businessId, ct))
            throw new ModuleDisabledException("O módulo Financeiro não está liberado para a sua empresa.");
    }

    private sealed record CachedModule(bool Enabled);
}

/// <summary>A unidade do header pertence à empresa do token? (lista do app, 10 min no Redis)</summary>
public sealed class UnitGuard
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private readonly IAppDirectory _app;
    private readonly ICacheStore _cache;

    public UnitGuard(IAppDirectory app, ICacheStore cache)
    {
        _app   = app;
        _cache = cache;
    }

    public async Task EnsureAsync(Guid businessId, Guid operationalUnitId, CancellationToken ct = default)
    {
        if (operationalUnitId == Guid.Empty) throw new FieldValidationException("X-Operational-Unit-Id", "Informe a unidade operacional.");
        var key = $"v1:units:{businessId}";
        var units = await _cache.GetOrSetAsync(key, c => _app.GetOperationalUnitsAsync(businessId, c), Ttl, ct);
        if (units.Contains(operationalUnitId)) return;

        // Unidade criada há pouco: confere na origem antes de recusar
        units = await _app.GetOperationalUnitsAsync(businessId, ct);
        await _cache.SetAsync(key, units, Ttl, ct);
        if (!units.Contains(operationalUnitId)) throw new ForbiddenException("Unidade operacional não pertence à sua empresa.");
    }
}

/// <summary>
/// Cadastros iniciais da empresa, criados no primeiro uso (tela ou orçamento aprovado): a conta
/// "Caixa" e as categorias básicas, incluindo a de sistema que recebe os orçamentos.
/// </summary>
public sealed class FinancialSetup
{
    private static readonly ConcurrentDictionary<Guid, bool> Ready = new();

    private static readonly (string Name, CategoryKind Kind, string? SystemKey)[] DefaultCategories =
    [
        ("Serviços (orçamentos)", CategoryKind.Income, Category.BudgetKey),
        ("Vendas", CategoryKind.Income, null),
        ("Outras receitas", CategoryKind.Income, null),
        ("Materiais", CategoryKind.Expense, null),
        ("Mão de obra", CategoryKind.Expense, null),
        ("Combustível e transporte", CategoryKind.Expense, null),
        ("Ferramentas e equipamentos", CategoryKind.Expense, null),
        ("Impostos e taxas", CategoryKind.Expense, null),
        ("Outras despesas", CategoryKind.Expense, null),
    ];

    private readonly IFinancialDbContext _db;

    public FinancialSetup(IFinancialDbContext db) => _db = db;

    public async Task EnsureAsync(Guid businessId, CancellationToken ct = default)
    {
        if (Ready.ContainsKey(businessId)) return;

        var hasAccount  = await _db.Accounts.AnyAsync(a => a.BusinessId == businessId, ct);
        var hasCategory = await _db.Categories.AnyAsync(c => c.BusinessId == businessId && c.SystemKey == Category.BudgetKey, ct);
        if (!hasAccount) _db.Accounts.Add(FinancialAccount.Create(businessId, "Caixa", FinancialAccountType.Cash, 0, isDefault: true, null));
        if (!hasCategory)
        {
            var existing = await _db.Categories.Where(c => c.BusinessId == businessId).Select(c => c.Name).ToListAsync(ct);
            foreach (var (name, kind, key) in DefaultCategories)
                if (key is not null || !existing.Contains(name))
                    _db.Categories.Add(Category.Create(businessId, name, kind, key, null));
        }

        if (!hasAccount || !hasCategory)
        {
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException)
            {
                // Outra requisição criou ao mesmo tempo (índices únicos de conta padrão e categoria de sistema)
                foreach (var entry in ((DbContext)_db).ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
                    entry.State = EntityState.Detached;
            }
        }
        Ready[businessId] = true;
    }

    /// <summary>Empresa excluída: esquece que os padrões já existem.</summary>
    public static void Forget(Guid businessId) => Ready.TryRemove(businessId, out _);

    public Task<Category> BudgetCategoryAsync(Guid businessId, CancellationToken ct) =>
        _db.Categories.FirstAsync(c => c.BusinessId == businessId && c.SystemKey == Category.BudgetKey, ct);

    public async Task<FinancialAccount> DefaultAccountAsync(Guid businessId, CancellationToken ct) =>
        await _db.Accounts.Where(a => a.BusinessId == businessId && a.IsActive).OrderByDescending(a => a.IsDefault).ThenBy(a => a.CreatedAt).FirstOrDefaultAsync(ct)
        ?? throw new FieldValidationException("accountId", "Cadastre uma conta financeira ativa.");
}

/// <summary>Busca e valida registros da empresa (outra empresa = não encontrado).</summary>
public sealed class Lookups
{
    private readonly IFinancialDbContext _db;
    private readonly IAppDirectory _app;

    public Lookups(IFinancialDbContext db, IAppDirectory app)
    {
        _db  = db;
        _app = app;
    }

    public async Task<FinancialAccount> AccountAsync(Guid businessId, Guid id, CancellationToken ct) =>
        await _db.Accounts.FirstOrDefaultAsync(a => a.Id == id && a.BusinessId == businessId, ct)
        ?? throw new FieldValidationException("accountId", "Conta não encontrada.");

    public async Task<Category?> CategoryAsync(Guid businessId, Guid? id, CancellationToken ct)
    {
        if (id is null) return null;
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == businessId, ct)
                       ?? throw new FieldValidationException("categoryId", "Categoria não encontrada.");
        return category.IsActive ? category : throw new FieldValidationException("categoryId", "Esta categoria foi removida.");
    }

    /// <summary>Contraparte daqui (id) ou cliente do app (clientId → contraparte cliente, criada ou atualizada).</summary>
    public async Task<Counterparty?> CounterpartyAsync(Guid businessId, Guid? counterpartyId, Guid? clientId, CancellationToken ct)
    {
        if (counterpartyId is not null)
            return await _db.Counterparties.FirstOrDefaultAsync(c => c.Id == counterpartyId && c.BusinessId == businessId, ct)
                   ?? throw new FieldValidationException("counterpartyId", "Contraparte não encontrada.");
        if (clientId is null) return null;

        var client = await _app.GetClientAsync(businessId, clientId.Value, ct)
                     ?? throw new FieldValidationException("clientId", "Cliente não encontrado.");
        return await UpsertClientAsync(businessId, client, ct);
    }

    public async Task<Counterparty> UpsertClientAsync(Guid businessId, AppClient client, CancellationToken ct)
    {
        var existing = await _db.Counterparties.FirstOrDefaultAsync(c => c.BusinessId == businessId && c.ClientId == client.Id, ct);
        if (existing is not null)
        {
            if (existing.Name != client.Name || (client.Email is not null && existing.Email != client.Email) || (client.Phone is not null && existing.Phone != client.Phone))
                existing.RefreshFromApp(client.Name, client.Document, client.Email, client.Phone);
            return existing;
        }
        var created = Counterparty.Create(businessId, CounterpartyType.Client, client.Id, client.Name, client.Document, client.Email, client.Phone, null, null);
        _db.Counterparties.Add(created);
        return created;
    }
}
