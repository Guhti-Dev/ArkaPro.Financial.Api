using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Domain;
using ArkaPro.Financial.Domain.Entities;
using ArkaPro.Financial.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Application.Services;

/// <summary>Entradas e saídas de caixa: avulsas (manuais) e baixas de título; estorno em vez de exclusão.</summary>
public sealed class MovementsService
{
    private readonly IFinancialDbContext _db;
    private readonly FinancialSetup _setup;
    private readonly Lookups _lookups;

    public MovementsService(IFinancialDbContext db, FinancialSetup setup, Lookups lookups)
    {
        _db      = db;
        _setup   = setup;
        _lookups = lookups;
    }

    public async Task<MovementListResult> ListAsync(UserContext user, MovementFilter filter, CancellationToken ct)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var query = _db.Movements.AsNoTracking().Where(m => m.BusinessId == user.BusinessId && m.OperationalUnitId == user.OperationalUnitId);
        if (filter.From is not null) { var from = CalendarDate.Normalize(filter.From.Value); query = query.Where(m => m.Date >= from); }
        if (filter.To is not null) { var to = CalendarDate.Normalize(filter.To.Value); query = query.Where(m => m.Date <= to); }
        if (filter.AccountId is not null) query = query.Where(m => m.AccountId == filter.AccountId);
        if (filter.Direction is not null) query = query.Where(m => m.Direction == filter.Direction);
        if (filter.CategoryId is not null) query = query.Where(m => m.CategoryId == filter.CategoryId);
        if (filter.Status is not null) query = query.Where(m => m.Status == filter.Status);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = $"%{filter.Search.Trim()}%";
            query = query.Where(m => EF.Functions.ILike(m.Description, term) || (m.Counterparty != null && EF.Functions.ILike(m.Counterparty.Name, term)));
        }

        var total = await query.CountAsync(ct);
        var sums = await query.Where(m => m.Status == MovementStatus.Active)
            .GroupBy(m => m.Direction)
            .Select(g => new { g.Key, Sum = g.Sum(m => m.Amount) })
            .ToListAsync(ct);
        var items = await query
            .Include(m => m.Account).Include(m => m.Category).Include(m => m.Counterparty)
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        return new MovementListResult(items.Select(ToView).ToList(), total, page, pageSize,
            sums.FirstOrDefault(s => s.Key == MovementDirection.In)?.Sum ?? 0,
            sums.FirstOrDefault(s => s.Key == MovementDirection.Out)?.Sum ?? 0);
    }

    public async Task<MovementView> CreateAsync(UserContext user, MovementRequest request, CancellationToken ct)
    {
        await _setup.EnsureAsync(user.BusinessId, ct);
        var account = request.AccountId is null
            ? await _setup.DefaultAccountAsync(user.BusinessId, ct)
            : await _lookups.AccountAsync(user.BusinessId, request.AccountId.Value, ct);
        var category = await _lookups.CategoryAsync(user.BusinessId, request.CategoryId, ct);
        var counterparty = await _lookups.CounterpartyAsync(user.BusinessId, request.CounterpartyId, request.ClientId, ct);

        var movement = Movement.CreateManual(user.BusinessId, user.OperationalUnitId, account, request.Direction, request.Amount, request.Date,
            category, counterparty, request.Description, user.UserId);
        _db.Movements.Add(movement);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(user, movement.Id, ct);
    }

    public async Task<MovementView> UpdateAsync(UserContext user, Guid id, MovementRequest request, CancellationToken ct)
    {
        var movement = await _db.Movements.FirstOrDefaultAsync(m => m.Id == id && m.BusinessId == user.BusinessId, ct)
                       ?? throw new NotFoundException("Movimentação não encontrada.");
        if (request.Direction != movement.Direction) throw new FieldValidationException("direction", "Não dá para trocar entrada por saída: estorne e lance de novo.");
        var account = request.AccountId is null
            ? await _db.Accounts.FirstAsync(a => a.Id == movement.AccountId, ct)
            : await _lookups.AccountAsync(user.BusinessId, request.AccountId.Value, ct);
        var category = await _lookups.CategoryAsync(user.BusinessId, request.CategoryId, ct);
        var counterparty = await _lookups.CounterpartyAsync(user.BusinessId, request.CounterpartyId, request.ClientId, ct);
        movement.Update(account, request.Amount, request.Date, category, counterparty, request.Description, user.UserId);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(user, id, ct);
    }

    /// <summary>Estorna: sai do saldo e, se era baixa, devolve o valor às parcelas (mesma transação).</summary>
    public async Task<MovementView> ReverseAsync(UserContext user, Guid id, ReverseRequest request, CancellationToken ct)
    {
        await _db.InTransactionAsync(async c =>
        {
            var movement = await _db.Movements.Include(m => m.Allocations).FirstOrDefaultAsync(m => m.Id == id && m.BusinessId == user.BusinessId, c)
                           ?? throw new NotFoundException("Movimentação não encontrada.");
            movement.Reverse(request.Reason, user.UserId);
            if (movement.Allocations.Count > 0)
            {
                var installmentIds = movement.Allocations.Select(a => a.InstallmentId).ToList();
                var titles = await _db.Titles.Include(t => t.Installments)
                    .Where(t => t.BusinessId == user.BusinessId && t.Installments.Any(i => installmentIds.Contains(i.Id)))
                    .ToListAsync(c);
                foreach (var allocation in movement.Allocations)
                    titles.First(t => t.Installments.Any(i => i.Id == allocation.InstallmentId)).Unsettle(allocation.InstallmentId, allocation.Amount);
            }
            try { await _db.SaveChangesAsync(c); }
            catch (DbUpdateConcurrencyException) { throw new ConflictException("O título desta baixa foi alterado agora há pouco. Recarregue e tente de novo."); }
            return true;
        }, ct);
        return await GetAsync(user, id, ct);
    }

    private async Task<MovementView> GetAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var movement = await _db.Movements.AsNoTracking()
                           .Include(m => m.Account).Include(m => m.Category).Include(m => m.Counterparty)
                           .FirstOrDefaultAsync(m => m.Id == id && m.BusinessId == user.BusinessId, ct)
                       ?? throw new NotFoundException("Movimentação não encontrada.");
        return ToView(movement);
    }

    public static MovementView ToView(Movement m) =>
        new(m.Id, m.Direction, m.Origin, m.Amount, m.Date, m.AccountId, m.Account?.Name, m.CategoryId, m.Category?.Name,
            m.CounterpartyId, m.Counterparty?.Name, m.TitleId, m.Description, m.Status, m.ReversedAt, m.ReversalReason, m.CreatedAt);
}
