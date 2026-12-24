using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using ArkaPro.Financial.Domain.Entities;
using ArkaPro.Financial.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Application.Services;

/// <summary>Contas a receber e a pagar: lista, detalhe, lançamento manual, baixa, vencimento e cancelamento.</summary>
public sealed class TitlesService
{
    private readonly IFinancialDbContext _db;
    private readonly FinancialSetup _setup;
    private readonly Lookups _lookups;

    public TitlesService(IFinancialDbContext db, FinancialSetup setup, Lookups lookups)
    {
        _db      = db;
        _setup   = setup;
        _lookups = lookups;
    }

    public async Task<TitleListResult> ListAsync(UserContext user, TitleFilter filter, CancellationToken ct)
    {
        var today = CalendarDate.TodayInBrazil();
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var query = _db.Titles.AsNoTracking().Where(t => t.BusinessId == user.BusinessId && t.OperationalUnitId == user.OperationalUnitId);
        if (filter.Kind is not null) query = query.Where(t => t.Kind == filter.Kind);
        if (filter.Origin is not null) query = query.Where(t => t.Origin == filter.Origin);
        if (filter.CounterpartyId is not null) query = query.Where(t => t.CounterpartyId == filter.CounterpartyId);
        if (filter.CategoryId is not null) query = query.Where(t => t.CategoryId == filter.CategoryId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = $"%{filter.Search.Trim()}%";
            query = query.Where(t => EF.Functions.ILike(t.Description, term)
                                     || (t.OriginReference != null && EF.Functions.ILike(t.OriginReference, term))
                                     || (t.Counterparty != null && EF.Functions.ILike(t.Counterparty.Name, term)));
        }

        var open = new[] { InstallmentStatus.Open, InstallmentStatus.Partial };
        query = filter.Status?.ToLowerInvariant() switch
        {
            "open"     => query.Where(t => t.Status == TitleStatus.Open || t.Status == TitleStatus.Partial),
            "overdue"  => query.Where(t => t.Status != TitleStatus.Canceled && t.Installments.Any(i => open.Contains(i.Status) && i.DueDate < today)),
            "partial"  => query.Where(t => t.Status == TitleStatus.Partial),
            "paid"     => query.Where(t => t.Status == TitleStatus.Paid),
            "canceled" => query.Where(t => t.Status == TitleStatus.Canceled),
            _          => query,
        };

        // Período pelo vencimento das parcelas em aberto (ou de qualquer parcela, para pagos/cancelados)
        if (filter.DueFrom is not null || filter.DueTo is not null)
        {
            var from = filter.DueFrom is null ? DateTime.MinValue : CalendarDate.Normalize(filter.DueFrom.Value);
            var to   = filter.DueTo is null ? DateTime.MaxValue : CalendarDate.Normalize(filter.DueTo.Value);
            query = query.Where(t => t.Installments.Any(i => i.Status != InstallmentStatus.Canceled && i.DueDate >= from && i.DueDate <= to));
        }

        var total = await query.CountAsync(ct);
        var totals = await query
            .SelectMany(t => t.Installments.Where(i => open.Contains(i.Status)))
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Open    = g.Sum(i => i.Amount - i.PaidAmount),
                Overdue = g.Where(i => i.DueDate < today).Sum(i => i.Amount - i.PaidAmount),
            })
            .FirstOrDefaultAsync(ct);

        var titles = await query
            .Include(t => t.Installments)
            .Include(t => t.Counterparty)
            .Include(t => t.Category)
            .OrderBy(t => t.Status == TitleStatus.Canceled || t.Status == TitleStatus.Paid)
            .ThenBy(t => t.Installments.Where(i => open.Contains(i.Status)).Min(i => (DateTime?)i.DueDate) ?? DateTime.MaxValue)
            .ThenByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .AsSplitQuery()
            .ToListAsync(ct);

        return new TitleListResult(titles.Select(t => ToSummary(t, today)).ToList(), total, page, pageSize,
            Money.Round(totals?.Open ?? 0), Money.Round(totals?.Overdue ?? 0));
    }

    public async Task<TitleDetailView> GetAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var title = await LoadAsync(user, id, tracking: false, ct);
        var today = CalendarDate.TodayInBrazil();
        var movements = await _db.Movements.AsNoTracking()
            .Include(m => m.Account).Include(m => m.Category).Include(m => m.Counterparty)
            .Where(m => m.BusinessId == user.BusinessId && m.TitleId == id)
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
        return new TitleDetailView(
            ToSummary(title, today),
            title.OperationalUnitId,
            title.ClientId,
            title.CanceledAt,
            title.Installments.OrderBy(i => i.Number).Select(i => ToView(i, today)).ToList(),
            title.Items.OrderBy(i => i.SortOrder).Select(i => new TitleItemView(i.Description, i.Quantity, i.UnitPrice, i.Total, i.ReferenceId)).ToList(),
            movements.Select(MovementsService.ToView).ToList());
    }

    public async Task<TitleDetailView> CreateAsync(UserContext user, TitleRequest request, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        var category = await _lookups.CategoryAsync(user.BusinessId, request.CategoryId, ct);
        var counterparty = await _lookups.CounterpartyAsync(user.BusinessId, request.CounterpartyId, request.ClientId, ct);
        var issue = request.IssueDate is null ? CalendarDate.TodayInBrazil() : CalendarDate.Normalize(request.IssueDate.Value);
        var plan = BuildPlan(request.Installments, request.TotalAmount, request.InstallmentCount, request.FirstDueDate ?? issue);

        var title = Title.Create(user.BusinessId, user.OperationalUnitId, request.Kind, TitleOrigin.Manual, null, null, null,
            counterparty, category, request.Description, issue, plan, null, user.UserId);
        _db.Titles.Add(title);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(user, title.Id, ct);
    }

    public async Task<TitleDetailView> UpdateAsync(UserContext user, Guid id, TitleUpdateRequest request, CancellationToken ct)
    {
        var title = await LoadAsync(user, id, tracking: true, ct);
        var category = await _lookups.CategoryAsync(user.BusinessId, request.CategoryId, ct);
        var counterparty = await _lookups.CounterpartyAsync(user.BusinessId, request.CounterpartyId, request.ClientId, ct);
        title.UpdateHeader(request.Description, category, counterparty, user.UserId);
        if (request.OpenInstallments is not null)
        {
            if (title.Origin == TitleOrigin.Budget)
                throw new DomainException("O valor de um título de orçamento segue o orçamento. Aqui você muda só os vencimentos.");
            title.ReplanOpenInstallments(request.OpenInstallments.Select(p => new PlannedInstallment(p.DueDate, p.Amount, p.Description)).ToList(), user.UserId);
        }
        await SaveAsync(ct);
        return await GetAsync(user, id, ct);
    }

    public async Task<TitleDetailView> ChangeDueDateAsync(UserContext user, Guid id, Guid installmentId, DueDateRequest request, CancellationToken ct)
    {
        var title = await LoadAsync(user, id, tracking: true, ct);
        title.ChangeDueDate(installmentId, request.DueDate, user.UserId);
        await SaveAsync(ct);
        return await GetAsync(user, id, ct);
    }

    public async Task<TitleDetailView> CancelAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var title = await LoadAsync(user, id, tracking: true, ct);
        if (title.Origin == TitleOrigin.Budget)
            throw new DomainException("Este título vem de um orçamento aprovado: ele é cancelado ao excluir o orçamento.");
        title.Cancel(user.UserId);
        await SaveAsync(ct);
        return await GetAsync(user, id, ct);
    }

    /// <summary>
    /// Baixa (recebimento/pagamento): gera a movimentação na conta e abate das parcelas, numa
    /// transação. Sem parcela informada, abate das mais antigas para as mais novas.
    /// </summary>
    public async Task<TitleDetailView> SettleAsync(UserContext user, Guid id, SettleRequest request, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        await _db.InTransactionAsync(async c =>
        {
            var title = await LoadAsync(user, id, tracking: true, c);
            if (title.IsCanceled) throw new DomainException("Este título foi cancelado.");
            var account = request.AccountId is null
                ? await _setup.DefaultAccountAsync(user.BusinessId, c)
                : await _lookups.AccountAsync(user.BusinessId, request.AccountId.Value, c);
            var amount = Money.Round(request.Amount);
            if (amount <= 0) throw new FieldValidationException("amount", "Informe um valor maior que zero.");

            var allocations = new List<(Guid, decimal)>();
            if (request.InstallmentId is not null)
            {
                allocations.Add((request.InstallmentId.Value, amount));
            }
            else
            {
                if (amount > title.OpenAmount) throw new FieldValidationException("amount", $"O valor passa do saldo do título (R$ {title.OpenAmount:N2}).");
                var left = amount;
                foreach (var installment in title.Installments.Where(i => i.RemainingAmount > 0).OrderBy(i => i.DueDate).ThenBy(i => i.Number))
                {
                    if (left <= 0) break;
                    var part = Math.Min(left, installment.RemainingAmount);
                    allocations.Add((installment.Id, part));
                    left = Money.Round(left - part);
                }
            }

            foreach (var (installmentId, value) in allocations) title.Settle(installmentId, value);
            var movement = Movement.CreateSettlement(title, account, amount, request.Date, request.Description, allocations, user.UserId);
            _db.Movements.Add(movement);
            await SaveAsync(c);
            return movement.Id;
        }, ct);
        return await GetAsync(user, id, ct);
    }

    private async Task<Title> LoadAsync(UserContext user, Guid id, bool tracking, CancellationToken ct)
    {
        var query = _db.Titles.Include(t => t.Installments).Include(t => t.Items).Include(t => t.Counterparty).Include(t => t.Category).AsSplitQuery();
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(t => t.Id == id && t.BusinessId == user.BusinessId, ct)
               ?? throw new NotFoundException("Título não encontrado.");
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("Este título foi alterado agora há pouco. Recarregue e tente de novo."); }
    }

    /// <summary>Parcelas do pedido: lista explícita ou total dividido em N, a cada 30 dias.</summary>
    private static IReadOnlyList<PlannedInstallment> BuildPlan(List<InstallmentInput>? installments, decimal? total, int? count, DateTime firstDue)
    {
        if (installments is { Count: > 0 })
            return installments.Select(i => new PlannedInstallment(i.DueDate, i.Amount, i.Description)).ToList();
        if (total is null or <= 0) throw new FieldValidationException("totalAmount", "Informe o valor.");
        var n = Math.Clamp(count ?? 1, 1, Title.MaxInstallments);
        var parts = Money.Split(Money.Round(total.Value), n);
        return parts.Select((amount, i) => new PlannedInstallment(CalendarDate.Normalize(firstDue).AddMonths(i), amount, n == 1 ? null : $"Parcela {i + 1}/{n}")).ToList();
    }

    public static TitleSummaryView ToSummary(Title t, DateTime today)
    {
        var next = t.Installments.Where(i => i.RemainingAmount > 0).OrderBy(i => i.DueDate).FirstOrDefault();
        return new TitleSummaryView(t.Id, t.Kind, t.Origin, t.OriginReference, t.OriginId, t.Description,
            t.CounterpartyId, t.Counterparty?.Name, t.CategoryId, t.Category?.Name,
            t.TotalAmount, t.PaidAmount, Money.Round(t.OpenAmount), t.Status, !t.IsCanceled && t.IsOverdue(today),
            next?.DueDate, t.Installments.Count(i => i.Status != InstallmentStatus.Canceled), t.IssueDate, t.CreatedAt);
    }

    private static InstallmentView ToView(Installment i, DateTime today) =>
        new(i.Id, i.Number, i.DueDate, i.Amount, i.PaidAmount, i.RemainingAmount, i.Status, i.IsOverdue(today), i.Description, i.PaidAt);
}
