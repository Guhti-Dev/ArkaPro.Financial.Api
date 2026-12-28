using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ArkaPro.Financial.Application.Services;

public sealed record BudgetImportStatus(int Pending);

public sealed record BudgetImportResult(int Queued);

/// <summary>
/// Orçamentos fechados antes de a organização ter o módulo Financeiro (o Order não gravou nada
/// aqui enquanto o módulo estava desligado). Compara os fechados do Order com os títulos de
/// origem Orçamento e pede o reenvio dos que faltam; o sync grava por PublicId, então repetir não duplica.
/// </summary>
public sealed class BudgetImportService
{
    private readonly IFinancialDbContext _db;
    private readonly IOrderBudgets _order;
    private readonly ILogger<BudgetImportService> _logger;

    public BudgetImportService(IFinancialDbContext db, IOrderBudgets order, ILogger<BudgetImportService> logger)
    {
        _db     = db;
        _order  = order;
        _logger = logger;
    }

    public async Task<BudgetImportStatus> GetAsync(UserContext user, CancellationToken ct) =>
        new((await MissingAsync(user.BusinessId, ct)).Count);

    public async Task<BudgetImportResult> ImportAsync(UserContext user, CancellationToken ct)
    {
        var missing = await MissingAsync(user.BusinessId, ct);
        var queued = await _order.ResyncAsync(user.BusinessId, missing, ct);
        _logger.LogInformation("Importação de orçamentos: {Queued} de {Missing} na fila (empresa {BusinessId}, usuário {UserId}).",
            queued, missing.Count, user.BusinessId, user.UserId);
        return new BudgetImportResult(queued);
    }

    private async Task<List<Guid>> MissingAsync(Guid businessId, CancellationToken ct)
    {
        var closed = await _order.GetClosedAsync(businessId, ct);
        if (closed.Count == 0) return [];
        var existing = await _db.Titles.AsNoTracking()
            .Where(t => t.BusinessId == businessId && t.Origin == TitleOrigin.Budget && t.OriginId != null)
            .Select(t => t.OriginId!.Value)
            .ToListAsync(ct);
        var have = existing.ToHashSet();
        return closed.Where(id => !have.Contains(id)).ToList();
    }
}
