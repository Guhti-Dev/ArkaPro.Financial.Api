using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Application.Services;

/// <summary>Painel do Financeiro: a receber, a pagar, recebido e pago no mês, saldo das contas e fluxo diário.</summary>
public sealed class DashboardService
{
    private const int UpcomingCount = 8;

    private readonly IFinancialDbContext _db;
    private readonly RegistersService _registers;

    public DashboardService(IFinancialDbContext db, RegistersService registers)
    {
        _db        = db;
        _registers = registers;
    }

    public async Task<FinancialSummary> GetAsync(UserContext user, int? year, int? month, CancellationToken ct)
    {
        var today = CalendarDate.TodayInBrazil();
        var y = year ?? today.Year;
        var m = Math.Clamp(month ?? today.Month, 1, 12);
        var from = new DateTime(y, m, 1, 0, 0, 0, DateTimeKind.Utc);
        var to   = from.AddMonths(1).AddDays(-1);
        var open = new[] { InstallmentStatus.Open, InstallmentStatus.Partial };

        var openInstallments = _db.Installments.AsNoTracking()
            .Where(i => open.Contains(i.Status))
            .Join(_db.Titles.Where(t => t.BusinessId == user.BusinessId && t.OperationalUnitId == user.OperationalUnitId && t.Status != TitleStatus.Canceled),
                i => i.TitleId, t => t.Id, (i, t) => new { t.Kind, i.DueDate, Remaining = i.Amount - i.PaidAmount, TitleId = t.Id });

        var totals = await openInstallments
            .GroupBy(x => x.Kind)
            .Select(g => new
            {
                Kind         = g.Key,
                Open         = g.Sum(x => x.Remaining),
                Overdue      = g.Where(x => x.DueDate < today).Sum(x => x.Remaining),
                OpenCount    = g.Select(x => x.TitleId).Distinct().Count(),
                OverdueCount = g.Where(x => x.DueDate < today).Select(x => x.TitleId).Distinct().Count(),
            })
            .ToListAsync(ct);

        OpenTotals TotalsOf(TitleKind kind)
        {
            var t = totals.FirstOrDefault(x => x.Kind == kind);
            return t is null ? new OpenTotals(0, 0, 0, 0) : new OpenTotals(Money.Round(t.Open), Money.Round(t.Overdue), t.OpenCount, t.OverdueCount);
        }

        var flow = await _db.Movements.AsNoTracking()
            .Where(x => x.BusinessId == user.BusinessId && x.OperationalUnitId == user.OperationalUnitId && x.Status == MovementStatus.Active && x.Date >= from && x.Date <= to)
            .GroupBy(x => x.Date)
            .Select(g => new
            {
                Date = g.Key,
                In   = g.Where(x => x.Direction == MovementDirection.In).Sum(x => x.Amount),
                Out  = g.Where(x => x.Direction == MovementDirection.Out).Sum(x => x.Amount),
            })
            .ToListAsync(ct);
        var byDay = flow.ToDictionary(f => f.Date);
        var cashFlow = Enumerable.Range(0, (to - from).Days + 1)
            .Select(d => from.AddDays(d))
            .Select(d => byDay.TryGetValue(d, out var f) ? new CashFlowDay(d, f.In, f.Out) : new CashFlowDay(d, 0, 0))
            .ToList();

        var upcoming = await _db.Installments.AsNoTracking()
            .Where(i => open.Contains(i.Status))
            .Join(_db.Titles.Where(t => t.BusinessId == user.BusinessId && t.OperationalUnitId == user.OperationalUnitId && t.Status != TitleStatus.Canceled),
                i => i.TitleId, t => t.Id, (i, t) => new { i, t })
            .OrderBy(x => x.i.DueDate)
            .Take(UpcomingCount)
            .Select(x => new UpcomingInstallment(x.t.Id, x.i.Id, x.t.Kind, x.t.Description, x.t.Counterparty != null ? x.t.Counterparty.Name : null,
                x.i.DueDate, x.i.Amount - x.i.PaidAmount, x.i.DueDate < today))
            .ToListAsync(ct);

        var accounts = await _registers.ListAccountsAsync(user, includeInactive: false, ct);
        return new FinancialSummary(y, m, TotalsOf(TitleKind.Receivable), TotalsOf(TitleKind.Payable),
            Money.Round(flow.Sum(f => f.In)), Money.Round(flow.Sum(f => f.Out)),
            Money.Round(accounts.Sum(a => a.Balance)), accounts, cashFlow, upcoming);
    }
}
