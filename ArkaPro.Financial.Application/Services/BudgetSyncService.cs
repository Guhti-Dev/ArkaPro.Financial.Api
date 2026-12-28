using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using ArkaPro.Financial.Domain.Entities;
using ArkaPro.Financial.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ArkaPro.Financial.Application.Services;

/// <summary>
/// Orçamentos aprovados vindos do arkapro-api (só com o módulo ligado; desligado, o controller responde module_off):
/// <list type="bullet">
/// <item>aprovado e sem título → cria o título a receber, com as parcelas da forma de pagamento;</item>
/// <item>aprovado, versão nova (editado) → o pago fica, as parcelas abertas dividem o novo saldo;</item>
/// <item>excluído → cancela o saldo em aberto (o que foi pago continua registrado).</item>
/// </list>
/// A mesma versão chegando de novo não muda nada (o arkapro-api reenvia até receber 200).
/// </summary>
public sealed class BudgetSyncService
{
    public const string Approved = "Approved";
    public const string Deleted = "Deleted";

    private readonly IFinancialDbContext _db;
    private readonly FinancialSetup _setup;
    private readonly Lookups _lookups;
    private readonly ILogger<BudgetSyncService> _logger;

    public BudgetSyncService(IFinancialDbContext db, FinancialSetup setup, Lookups lookups, ILogger<BudgetSyncService> logger)
    {
        _db      = db;
        _setup   = setup;
        _lookups = lookups;
        _logger  = logger;
    }

    public async Task<BudgetSyncResult> SyncAsync(BudgetSyncRequest request, CancellationToken ct)
    {
        if (request.BusinessId == Guid.Empty || request.BudgetPublicId == Guid.Empty || request.OperationalUnitId == Guid.Empty)
            throw new FieldValidationException("budget", "Orçamento sem empresa, unidade ou id público.");

        var title = await _db.Titles.Include(t => t.Installments).Include(t => t.Items).Include(t => t.Counterparty)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.BusinessId == request.BusinessId && t.Origin == TitleOrigin.Budget && t.OriginId == request.BudgetPublicId, ct);

        if (string.Equals(request.Status, Deleted, StringComparison.OrdinalIgnoreCase))
        {
            if (title is null) return new BudgetSyncResult(null, "ignored");
            if (title.IsCanceled) return new BudgetSyncResult(title.Id, "unchanged");
            title.Cancel(null);
            await SaveAsync(ct);
            _logger.LogInformation("Orçamento {Number} excluído: título {Title} cancelado (pago R$ {Paid}).", request.Number, title.Id, title.PaidAmount);
            return new BudgetSyncResult(title.Id, "canceled");
        }

        if (!string.Equals(request.Status, Approved, StringComparison.OrdinalIgnoreCase))
            throw new FieldValidationException("status", "Status do orçamento deve ser Approved ou Deleted.");

        await _setup.EnsureAsync(request.BusinessId, ct);
        var client = await _lookups.UpsertClientAsync(request.BusinessId,
            new AppClient(request.ClientId, request.ClientName, request.ClientDocument, request.ClientEmail, request.ClientPhone), ct);
        var description = Describe(request);
        var items = request.Items?.Select(i => new PlannedItem(i.Description, i.Quantity, i.UnitPrice, i.Total, i.ServiceId)).ToList();

        if (title is null)
        {
            var approvedOn = request.DecisionDate is null ? CalendarDate.TodayInBrazil() : CalendarDate.Normalize(request.DecisionDate.Value);
            var plan = BudgetSchedule.Build(request.Total, request.Payment, request.PaymentType, approvedOn);
            if (plan.Count == 0) return new BudgetSyncResult(null, "ignored");   // orçamento de valor zero

            var category = await _setup.BudgetCategoryAsync(request.BusinessId, ct);
            title = Title.Create(request.BusinessId, request.OperationalUnitId, TitleKind.Receivable, TitleOrigin.Budget,
                request.BudgetPublicId, request.BudgetVersionId, request.Number, client, category, description, approvedOn, plan, items, null);
            _db.Titles.Add(title);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // O mesmo envio chegou duas vezes ao mesmo tempo (índice único da origem): o outro criou
                var exists = await _db.Titles.AsNoTracking().AnyAsync(t => t.BusinessId == request.BusinessId && t.Origin == TitleOrigin.Budget && t.OriginId == request.BudgetPublicId, CancellationToken.None);
                if (exists) return new BudgetSyncResult(null, "unchanged");
                throw;
            }
            return new BudgetSyncResult(title.Id, "created");
        }

        title.RefreshClient(client);
        if (title.IsCanceled || title.OriginVersionId == request.BudgetVersionId)
        {
            await SaveAsync(ct);   // pode ter atualizado o nome do cliente
            return new BudgetSyncResult(title.Id, "unchanged");
        }

        title.ApplyNewTotal(request.Total, request.BudgetVersionId, description, items);
        await SaveAsync(ct);
        return new BudgetSyncResult(title.Id, "updated");
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("Título alterado ao mesmo tempo; o arkapro-api tenta de novo."); }
    }

    private static string Describe(BudgetSyncRequest r)
    {
        var text = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        var label = $"Orçamento {r.Number} — {r.ClientName}";
        return text is null ? label : $"{label}: {text}";
    }
}

/// <summary>Empresa excluída no painel: apaga todo o financeiro dela.</summary>
public sealed class BusinessDataService
{
    private readonly IFinancialDbContext _db;

    public BusinessDataService(IFinancialDbContext db) => _db = db;

    public async Task<int> DeleteAllAsync(Guid businessId, CancellationToken ct)
    {
        var deleted = await _db.InTransactionAsync(async c =>
        {
            var titleIds = _db.Titles.Where(t => t.BusinessId == businessId).Select(t => t.Id);
            var movementIds = _db.Movements.Where(m => m.BusinessId == businessId).Select(m => m.Id);
            var n = await _db.MovementAllocations.Where(a => movementIds.Contains(a.MovementId)).ExecuteDeleteAsync(c);
            n += await _db.Movements.Where(m => m.BusinessId == businessId).ExecuteDeleteAsync(c);
            n += await _db.Installments.Where(i => titleIds.Contains(i.TitleId)).ExecuteDeleteAsync(c);
            n += await _db.TitleItems.Where(i => titleIds.Contains(i.TitleId)).ExecuteDeleteAsync(c);
            n += await _db.Titles.Where(t => t.BusinessId == businessId).ExecuteDeleteAsync(c);
            n += await _db.Counterparties.Where(x => x.BusinessId == businessId).ExecuteDeleteAsync(c);
            n += await _db.Categories.Where(x => x.BusinessId == businessId).ExecuteDeleteAsync(c);
            n += await _db.Accounts.Where(x => x.BusinessId == businessId).ExecuteDeleteAsync(c);
            n += await _db.ModuleStates.Where(x => x.BusinessId == businessId).ExecuteDeleteAsync(c);
            return n;
        }, ct);
        FinancialSetup.Forget(businessId);
        return deleted;
    }
}
