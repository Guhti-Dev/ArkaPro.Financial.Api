using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using ArkaPro.Financial.Domain.Entities;
using ArkaPro.Financial.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Application.Services;

/// <summary>Cadastros: contas financeiras, categorias e contrapartes (fornecedores e outros).</summary>
public sealed class RegistersService
{
    private readonly IFinancialDbContext _db;
    private readonly FinancialSetup _setup;

    public RegistersService(IFinancialDbContext db, FinancialSetup setup)
    {
        _db    = db;
        _setup = setup;
    }

    // ── Contas ───────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<AccountView>> ListAccountsAsync(UserContext user, bool includeInactive, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        var accounts = await _db.Accounts.AsNoTracking()
            .Where(a => a.BusinessId == user.BusinessId && (includeInactive || a.IsActive))
            .OrderByDescending(a => a.IsDefault).ThenBy(a => a.Name)
            .ToListAsync(ct);
        var balances = await BalancesAsync(user.BusinessId, ct);
        return accounts.Select(a => ToView(a, balances)).ToList();
    }

    public async Task<AccountView> CreateAccountAsync(UserContext user, AccountRequest request, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        var account = FinancialAccount.Create(user.BusinessId, request.Name, request.Type, request.OpeningBalance, false, user.UserId);
        _db.Accounts.Add(account);
        if (request.IsDefault) await MakeDefaultAsync(user, account, ct);
        await _db.SaveChangesAsync(ct);
        return ToView(account, await BalancesAsync(user.BusinessId, ct));
    }

    public async Task<AccountView> UpdateAccountAsync(UserContext user, Guid id, AccountRequest request, CancellationToken ct)
    {
        var account = await FindAccountAsync(user, id, ct);
        account.Update(request.Name, request.Type, request.OpeningBalance, user.UserId);
        if (request.IsDefault && !account.IsDefault) await MakeDefaultAsync(user, account, ct);
        await _db.SaveChangesAsync(ct);
        return ToView(account, await BalancesAsync(user.BusinessId, ct));
    }

    public async Task DeactivateAccountAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var account = await FindAccountAsync(user, id, ct);
        var others = await _db.Accounts.Where(a => a.BusinessId == user.BusinessId && a.IsActive && a.Id != id).OrderBy(a => a.CreatedAt).ToListAsync(ct);
        if (others.Count == 0) throw new DomainException("A empresa precisa de pelo menos uma conta ativa.");
        var wasDefault = account.IsDefault;
        account.Deactivate(user.UserId);
        await _db.SaveChangesAsync(ct);   // libera o índice de conta padrão antes de passar para outra
        if (wasDefault)
        {
            others[0].SetDefault(true, user.UserId);
            await _db.SaveChangesAsync(ct);
        }
    }

    private async Task MakeDefaultAsync(UserContext user, FinancialAccount account, CancellationToken ct)
    {
        var current = await _db.Accounts.Where(a => a.BusinessId == user.BusinessId && a.IsDefault && a.Id != account.Id).ToListAsync(ct);
        foreach (var other in current) other.SetDefault(false, user.UserId);
        if (current.Count > 0) await _db.SaveChangesAsync(ct);   // índice único: tira a antiga primeiro
        account.SetDefault(true, user.UserId);
    }

    private async Task<FinancialAccount> FindAccountAsync(UserContext user, Guid id, CancellationToken ct) =>
        await _db.Accounts.FirstOrDefaultAsync(a => a.Id == id && a.BusinessId == user.BusinessId, ct)
        ?? throw new NotFoundException("Conta não encontrada.");

    /// <summary>Soma das movimentações ativas por conta.</summary>
    public async Task<Dictionary<Guid, decimal>> BalancesAsync(Guid businessId, CancellationToken ct) =>
        await _db.Movements.AsNoTracking()
            .Where(m => m.BusinessId == businessId && m.Status == MovementStatus.Active)
            .GroupBy(m => m.AccountId)
            .Select(g => new { g.Key, Sum = g.Sum(m => m.Direction == MovementDirection.In ? m.Amount : -m.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);

    public static AccountView ToView(FinancialAccount a, IReadOnlyDictionary<Guid, decimal> balances) =>
        new(a.Id, a.Name, a.Type, a.OpeningBalance, Money.Round(a.OpeningBalance + balances.GetValueOrDefault(a.Id)), a.IsDefault, a.IsActive);

    // ── Categorias ───────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<CategoryView>> ListCategoriesAsync(UserContext user, CategoryKind? kind, bool includeInactive, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        return await _db.Categories.AsNoTracking()
            .Where(c => c.BusinessId == user.BusinessId && (includeInactive || c.IsActive) && (kind == null || c.Kind == kind))
            .OrderBy(c => c.Kind).ThenBy(c => c.Name)
            .Select(c => new CategoryView(c.Id, c.Name, c.Kind, c.SystemKey != null, c.IsActive))
            .ToListAsync(ct);
    }

    public async Task<CategoryView> CreateCategoryAsync(UserContext user, CategoryRequest request, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        await EnsureUniqueCategoryAsync(user, request.Name, request.Kind, null, ct);
        var category = Category.Create(user.BusinessId, request.Name, request.Kind, null, user.UserId);
        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);
        return new CategoryView(category.Id, category.Name, category.Kind, false, true);
    }

    public async Task<CategoryView> RenameCategoryAsync(UserContext user, Guid id, CategoryRequest request, CancellationToken ct)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == user.BusinessId, ct)
                       ?? throw new NotFoundException("Categoria não encontrada.");
        await EnsureUniqueCategoryAsync(user, request.Name, category.Kind, id, ct);
        category.Rename(request.Name, user.UserId);
        await _db.SaveChangesAsync(ct);
        return new CategoryView(category.Id, category.Name, category.Kind, category.SystemKey != null, category.IsActive);
    }

    public async Task DeactivateCategoryAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == user.BusinessId, ct)
                       ?? throw new NotFoundException("Categoria não encontrada.");
        category.Deactivate(user.UserId);
        await _db.SaveChangesAsync(ct);
    }

    private async Task EnsureUniqueCategoryAsync(UserContext user, string name, CategoryKind kind, Guid? exceptId, CancellationToken ct)
    {
        var normalized = name.Trim().ToLower();
        if (await _db.Categories.AnyAsync(c => c.BusinessId == user.BusinessId && c.Kind == kind && c.IsActive && c.Id != exceptId && c.Name.ToLower() == normalized, ct))
            throw new FieldValidationException("name", "Já existe uma categoria com esse nome.");
    }

    // ── Contrapartes ─────────────────────────────────────────────────────────

    public async Task<PagedResult<CounterpartyView>> ListCounterpartiesAsync(UserContext user, CounterpartyType? type, string? search, bool includeInactive,
        int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _db.Counterparties.AsNoTracking().Where(c => c.BusinessId == user.BusinessId && (includeInactive || c.IsActive) && (type == null || c.Type == type));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Name, term) || (c.Document != null && EF.Functions.ILike(c.Document, term)));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(c => c.Name).Skip((page - 1) * pageSize).Take(pageSize).Select(c => ToView(c)).ToListAsync(ct);
        return new PagedResult<CounterpartyView>(items, total, page, pageSize);
    }

    public async Task<CounterpartyView> CreateCounterpartyAsync(UserContext user, CounterpartyRequest request, CancellationToken ct)
    {
        if (request.Type == CounterpartyType.Client)
            throw new FieldValidationException("type", "Clientes vêm do cadastro de clientes do app.");
        var counterparty = Counterparty.Create(user.BusinessId, request.Type, null, request.Name, request.Document, request.Email, request.Phone, request.Notes, user.UserId);
        _db.Counterparties.Add(counterparty);
        await _db.SaveChangesAsync(ct);
        return ToView(counterparty);
    }

    public async Task<CounterpartyView> UpdateCounterpartyAsync(UserContext user, Guid id, CounterpartyRequest request, CancellationToken ct)
    {
        var counterparty = await FindCounterpartyAsync(user, id, ct);
        if (counterparty.Type == CounterpartyType.Client)
            throw new DomainException("Os dados do cliente são editados no cadastro de clientes do app.");
        counterparty.Update(request.Name, request.Document, request.Email, request.Phone, request.Notes, user.UserId);
        await _db.SaveChangesAsync(ct);
        return ToView(counterparty);
    }

    public async Task DeactivateCounterpartyAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var counterparty = await FindCounterpartyAsync(user, id, ct);
        counterparty.Deactivate(user.UserId);
        await _db.SaveChangesAsync(ct);
    }

    private async Task<Counterparty> FindCounterpartyAsync(UserContext user, Guid id, CancellationToken ct) =>
        await _db.Counterparties.FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == user.BusinessId, ct)
        ?? throw new NotFoundException("Contraparte não encontrada.");

    private static CounterpartyView ToView(Counterparty c) =>
        new(c.Id, c.Type, c.ClientId, c.Name, c.Document, c.Email, c.Phone, c.Notes, c.IsActive);
}
