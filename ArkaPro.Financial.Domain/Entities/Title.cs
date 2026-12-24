using ArkaPro.Financial.Domain.Exceptions;

namespace ArkaPro.Financial.Domain.Entities;

/// <summary>Parcela planejada (data, valor, rótulo) antes de virar <see cref="Installment"/>.</summary>
public sealed record PlannedInstallment(DateTime DueDate, decimal Amount, string? Description);

/// <summary>Item do título (o que foi vendido/comprado). Nos orçamentos, uma cópia dos serviços.</summary>
public sealed record PlannedItem(string Description, decimal Quantity, decimal UnitPrice, decimal Total, Guid? ReferenceId);

/// <summary>
/// Conta a receber ou a pagar, dividida em parcelas. O valor pago vem das baixas
/// (<see cref="MovementAllocation"/>); o status é recalculado a cada mudança. Vencido não é status:
/// é parcela em aberto com vencimento no passado (calculado na leitura).
/// </summary>
public class Title : Audited
{
    public const int DescriptionMaxLength = 300;
    public const int ReferenceMaxLength = 40;
    public const int MaxInstallments = 120;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid OperationalUnitId { get; private set; }
    public TitleKind Kind { get; private set; }
    public TitleOrigin Origin { get; private set; }
    /// <summary>Id da origem: no orçamento, o CD_PUBLICO (o mesmo em todas as versões).</summary>
    public Guid? OriginId { get; private set; }
    /// <summary>Versão da origem já aplicada (no orçamento, o CD_ORCAMENTO da versão). Evita reaplicar.</summary>
    public Guid? OriginVersionId { get; private set; }
    /// <summary>Número legível da origem (ex.: número do orçamento).</summary>
    public string? OriginReference { get; private set; }
    public Guid? CounterpartyId { get; private set; }
    public Counterparty? Counterparty { get; private set; }
    /// <summary>CD_CLIENTE do app (cópia, para filtrar sem juntar com a contraparte).</summary>
    public Guid? ClientId { get; private set; }
    public Guid? CategoryId { get; private set; }
    public Category? Category { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public decimal TotalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public TitleStatus Status { get; private set; }
    public DateTime IssueDate { get; private set; }
    public DateTime? CanceledAt { get; private set; }
    /// <summary>Concorrência otimista (xmin): duas baixas ao mesmo tempo não se perdem.</summary>
    public uint Version { get; private set; }

    public List<Installment> Installments { get; private set; } = new();
    public List<TitleItem> Items { get; private set; } = new();

    private Title() { }

    public static Title Create(Guid businessId, Guid operationalUnitId, TitleKind kind, TitleOrigin origin,
        Guid? originId, Guid? originVersionId, string? originReference, Counterparty? counterparty, Category? category,
        string description, DateTime issueDate, IReadOnlyList<PlannedInstallment> installments, IReadOnlyList<PlannedItem>? items, Guid? userId)
    {
        if (category is not null && category.Kind != (kind == TitleKind.Receivable ? CategoryKind.Income : CategoryKind.Expense))
            throw new FieldValidationException("categoryId", kind == TitleKind.Receivable ? "Use uma categoria de receita." : "Use uma categoria de despesa.");

        var title = new Title
        {
            Id                = Guid.NewGuid(),
            BusinessId        = businessId,
            OperationalUnitId = operationalUnitId,
            Kind              = kind,
            Origin            = origin,
            OriginId          = originId,
            OriginVersionId   = originVersionId,
            OriginReference   = Text.Clip(originReference, ReferenceMaxLength),
            IssueDate         = CalendarDate.Normalize(issueDate),
            Status            = TitleStatus.Open,
        };
        title.SetCounterparty(counterparty);
        title.CategoryId  = category?.Id;
        title.Description = RequireDescription(description);
        title.AddInstallments(installments, 1);
        title.ReplaceItems(items);
        title.Recalculate();
        title.Created(userId);
        return title;
    }

    public bool IsCanceled => Status == TitleStatus.Canceled;

    /// <summary>Em aberto = parcelas não canceladas menos o que já foi pago.</summary>
    public decimal OpenAmount => Installments.Where(i => i.Status != InstallmentStatus.Canceled).Sum(i => i.RemainingAmount);

    public bool IsOverdue(DateTime today) => Installments.Any(i => i.IsOverdue(today));

    public Installment GetInstallment(Guid installmentId) =>
        Installments.FirstOrDefault(i => i.Id == installmentId) ?? throw new NotFoundException("Parcela não encontrada.");

    /// <summary>Dados do cabeçalho (manual): descrição, categoria e contraparte.</summary>
    public void UpdateHeader(string description, Category? category, Counterparty? counterparty, Guid? userId)
    {
        EnsureNotCanceled();
        if (category is not null && category.Kind != (Kind == TitleKind.Receivable ? CategoryKind.Income : CategoryKind.Expense))
            throw new FieldValidationException("categoryId", Kind == TitleKind.Receivable ? "Use uma categoria de receita." : "Use uma categoria de despesa.");
        Description = RequireDescription(description);
        CategoryId  = category?.Id;
        if (Origin != TitleOrigin.Budget) SetCounterparty(counterparty);   // no orçamento, o cliente vem dele
        Touched(userId);
    }

    /// <summary>
    /// Novo plano de parcelas para o que está em aberto (manual): parcelas com pagamento ficam;
    /// as em aberto são trocadas pelas novas. A soma tem que fechar com o total.
    /// </summary>
    public void ReplanOpenInstallments(IReadOnlyList<PlannedInstallment> openPlan, Guid? userId)
    {
        EnsureNotCanceled();
        var kept = Installments.Where(i => i.PaidAmount > 0 && i.Status != InstallmentStatus.Canceled).ToList();
        var newTotal = Money.Round(kept.Sum(i => i.Amount) + openPlan.Sum(p => p.Amount));
        if (newTotal <= 0) throw new FieldValidationException("installments", "O total precisa ser maior que zero.");
        foreach (var open in Installments.Where(i => i.PaidAmount == 0 && i.Status != InstallmentStatus.Canceled))
            open.Cancel();
        AddInstallments(openPlan, NextNumber());
        Recalculate();
        Touched(userId);
    }

    /// <summary>
    /// A origem mudou de valor (orçamento aprovado editado): o que já foi pago fica; as parcelas em
    /// aberto passam a dividir o novo saldo, mantendo quantidade e datas. Sem parcela em aberto e com
    /// saldo novo, cria uma para daqui a 30 dias.
    /// </summary>
    public void ApplyNewTotal(decimal newTotal, Guid? originVersionId, string description, IReadOnlyList<PlannedItem>? items)
    {
        if (IsCanceled) return;
        newTotal = Money.Round(newTotal);
        var withPayment = Installments.Where(i => i.PaidAmount > 0 && i.Status != InstallmentStatus.Canceled).ToList();
        var open = Installments.Where(i => i.PaidAmount == 0 && i.Status != InstallmentStatus.Canceled).OrderBy(i => i.Number).ToList();

        // Parcelas parciais param no que já foi pago; o resto do saldo vai para as abertas
        var committed = withPayment.Sum(i => i.Amount);
        var remaining = Money.Round(newTotal - committed);
        if (remaining < 0)
        {
            // Novo total menor do que o já comprometido: reduz as parciais até o pago
            foreach (var partial in withPayment.Where(i => i.Status == InstallmentStatus.Partial))
            {
                var cut = Math.Min(-remaining, partial.RemainingAmount);
                partial.ChangeAmount(partial.Amount - cut);
                remaining = Money.Round(remaining + cut);
                if (remaining >= 0) break;
            }
            remaining = Math.Max(0, remaining);
        }

        if (open.Count == 0)
        {
            if (remaining > 0)
                Installments.Add(Installment.Create(Id, NextNumber(), CalendarDate.TodayInBrazil().AddDays(30), remaining, "Saldo"));
        }
        else if (remaining == 0)
        {
            foreach (var i in open) i.Cancel();
        }
        else
        {
            var parts = Money.Split(remaining, open.Count);
            for (var n = 0; n < open.Count; n++) open[n].ChangeAmount(parts[n]);
        }

        OriginVersionId = originVersionId;
        Description     = RequireDescription(description);
        ReplaceItems(items);
        Recalculate();
        Touched(null);
    }

    /// <summary>Recebe/paga parte ou toda a parcela (a movimentação guarda o dinheiro; aqui, o abatimento).</summary>
    public void Settle(Guid installmentId, decimal amount)
    {
        EnsureNotCanceled();
        GetInstallment(installmentId).Settle(Money.Round(amount));
        Recalculate();
    }

    /// <summary>Movimentação estornada: devolve o valor à parcela (vale até para título cancelado).</summary>
    public void Unsettle(Guid installmentId, decimal amount)
    {
        GetInstallment(installmentId).Unsettle(Money.Round(amount));
        Recalculate();
    }

    public void ChangeDueDate(Guid installmentId, DateTime dueDate, Guid? userId)
    {
        EnsureNotCanceled();
        GetInstallment(installmentId).ChangeDueDate(dueDate);
        Touched(userId);
    }

    /// <summary>Cancela o saldo em aberto; o que já foi pago continua registrado.</summary>
    public void Cancel(Guid? userId)
    {
        if (IsCanceled) return;
        foreach (var i in Installments.Where(i => i.Status != InstallmentStatus.Canceled))
        {
            if (i.PaidAmount == 0) i.Cancel();
            else if (i.RemainingAmount > 0) i.ChangeAmount(i.PaidAmount);   // parcial: fecha no que foi pago
        }
        CanceledAt = DateTime.UtcNow;
        Recalculate();
        Status = TitleStatus.Canceled;
        Touched(userId);
    }

    public void RefreshClient(Counterparty counterparty)
    {
        if (Origin == TitleOrigin.Budget) SetCounterparty(counterparty);
    }

    private void SetCounterparty(Counterparty? counterparty)
    {
        CounterpartyId = counterparty?.Id;
        ClientId       = counterparty?.ClientId;
    }

    private void AddInstallments(IReadOnlyList<PlannedInstallment> plan, int firstNumber)
    {
        if (plan.Count == 0) throw new FieldValidationException("installments", "Informe ao menos uma parcela.");
        if (plan.Count + Installments.Count > MaxInstallments) throw new FieldValidationException("installments", $"No máximo {MaxInstallments} parcelas.");
        if (plan.Any(p => p.Amount <= 0)) throw new FieldValidationException("installments", "Cada parcela precisa de um valor maior que zero.");
        var n = firstNumber;
        foreach (var p in plan.OrderBy(p => p.DueDate))
            Installments.Add(Installment.Create(Id, n++, p.DueDate, p.Amount, p.Description));
    }

    private void ReplaceItems(IReadOnlyList<PlannedItem>? items)
    {
        if (items is null) return;
        Items.Clear();
        var order = 0;
        foreach (var item in items) Items.Add(TitleItem.Create(Id, order++, item));
    }

    private int NextNumber() => Installments.Count == 0 ? 1 : Installments.Max(i => i.Number) + 1;

    private void Recalculate()
    {
        var active = Installments.Where(i => i.Status != InstallmentStatus.Canceled).ToList();
        TotalAmount = Money.Round(active.Sum(i => i.Amount));
        PaidAmount  = Money.Round(Installments.Sum(i => i.PaidAmount));
        if (IsCanceled) return;
        Status = active.Count > 0 && active.All(i => i.Status == InstallmentStatus.Paid) ? TitleStatus.Paid
            : PaidAmount > 0 ? TitleStatus.Partial
            : TitleStatus.Open;
    }

    private void EnsureNotCanceled()
    {
        if (IsCanceled) throw new DomainException("Este título foi cancelado.");
    }

    private static string RequireDescription(string description) =>
        Text.Clip(description, DescriptionMaxLength) ?? throw new FieldValidationException("description", "Informe a descrição.");
}

public class Installment
{
    public const int DescriptionMaxLength = 60;

    public Guid Id { get; private set; }
    public Guid TitleId { get; private set; }
    public int Number { get; private set; }
    public DateTime DueDate { get; private set; }
    public decimal Amount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public InstallmentStatus Status { get; private set; }
    public string? Description { get; private set; }
    public DateTime? PaidAt { get; private set; }

    private Installment() { }

    internal static Installment Create(Guid titleId, int number, DateTime dueDate, decimal amount, string? description) => new()
    {
        Id          = Guid.NewGuid(),
        TitleId     = titleId,
        Number      = number,
        DueDate     = CalendarDate.Normalize(dueDate),
        Amount      = Money.Round(amount),
        Status      = InstallmentStatus.Open,
        Description = Text.Clip(description, DescriptionMaxLength),
    };

    public decimal RemainingAmount => Status == InstallmentStatus.Canceled ? 0 : Math.Max(0, Money.Round(Amount - PaidAmount));

    public bool IsOverdue(DateTime today) => Status is InstallmentStatus.Open or InstallmentStatus.Partial && DueDate < today && RemainingAmount > 0;

    internal void Settle(decimal amount)
    {
        if (Status == InstallmentStatus.Canceled) throw new DomainException("Esta parcela foi cancelada.");
        if (amount <= 0) throw new FieldValidationException("amount", "Informe um valor maior que zero.");
        if (amount > RemainingAmount) throw new FieldValidationException("amount", $"O valor passa do saldo da parcela (R$ {RemainingAmount:N2}).");
        PaidAmount = Money.Round(PaidAmount + amount);
        UpdateStatus();
    }

    internal void Unsettle(decimal amount)
    {
        PaidAmount = Math.Max(0, Money.Round(PaidAmount - amount));
        if (Status != InstallmentStatus.Canceled) UpdateStatus();
    }

    internal void ChangeDueDate(DateTime dueDate)
    {
        if (Status is InstallmentStatus.Paid or InstallmentStatus.Canceled) throw new DomainException("Só parcelas em aberto mudam de vencimento.");
        DueDate = CalendarDate.Normalize(dueDate);
    }

    internal void ChangeAmount(decimal amount)
    {
        Amount = Money.Round(Math.Max(amount, PaidAmount));
        UpdateStatus();
    }

    internal void Cancel() => Status = InstallmentStatus.Canceled;

    private void UpdateStatus()
    {
        if (PaidAmount >= Amount && Amount > 0)
        {
            Status = InstallmentStatus.Paid;
            PaidAt ??= DateTime.UtcNow;
        }
        else
        {
            Status = PaidAmount > 0 ? InstallmentStatus.Partial : InstallmentStatus.Open;
            PaidAt = null;
        }
    }
}

public class TitleItem
{
    public const int DescriptionMaxLength = 200;

    public Guid Id { get; private set; }
    public Guid TitleId { get; private set; }
    public int SortOrder { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Total { get; private set; }
    /// <summary>Id do que foi vendido na origem (no orçamento, o CD_SERVICO).</summary>
    public Guid? ReferenceId { get; private set; }

    private TitleItem() { }

    internal static TitleItem Create(Guid titleId, int order, PlannedItem item) => new()
    {
        Id          = Guid.NewGuid(),
        TitleId     = titleId,
        SortOrder   = order,
        Description = Text.Clip(item.Description, DescriptionMaxLength) ?? "Item",
        Quantity    = item.Quantity,
        UnitPrice   = Money.Round(item.UnitPrice),
        Total       = Money.Round(item.Total),
        ReferenceId = item.ReferenceId,
    };
}
