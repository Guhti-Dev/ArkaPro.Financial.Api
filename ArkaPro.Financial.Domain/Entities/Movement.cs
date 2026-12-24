using ArkaPro.Financial.Domain.Exceptions;

namespace ArkaPro.Financial.Domain.Entities;

/// <summary>
/// Dinheiro que entrou ou saiu de uma conta, numa data. Pode ser avulso (manual) ou a baixa de
/// parcelas (<see cref="Allocations"/>: uma movimentação pode quitar várias parcelas, cada uma
/// com o seu valor). Não se apaga: estorna, e o estorno devolve o valor às parcelas.
/// </summary>
public class Movement : Audited
{
    public const int DescriptionMaxLength = 300;
    public const int ReasonMaxLength = 200;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid OperationalUnitId { get; private set; }
    public Guid AccountId { get; private set; }
    public FinancialAccount? Account { get; private set; }
    public MovementDirection Direction { get; private set; }
    public MovementOrigin Origin { get; private set; }
    public decimal Amount { get; private set; }
    public DateTime Date { get; private set; }
    public Guid? CategoryId { get; private set; }
    public Category? Category { get; private set; }
    public Guid? CounterpartyId { get; private set; }
    public Counterparty? Counterparty { get; private set; }
    public Guid? ClientId { get; private set; }
    /// <summary>Título baixado (atalho para a tela do título; as parcelas ficam nas alocações).</summary>
    public Guid? TitleId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public MovementStatus Status { get; private set; }
    public DateTime? ReversedAt { get; private set; }
    public Guid? ReversedByUserId { get; private set; }
    public string? ReversalReason { get; private set; }

    public List<MovementAllocation> Allocations { get; private set; } = new();

    private Movement() { }

    public static Movement CreateManual(Guid businessId, Guid operationalUnitId, FinancialAccount account, MovementDirection direction,
        decimal amount, DateTime date, Category? category, Counterparty? counterparty, string description, Guid? userId)
    {
        if (category is not null && category.Kind != (direction == MovementDirection.In ? CategoryKind.Income : CategoryKind.Expense))
            throw new FieldValidationException("categoryId", direction == MovementDirection.In ? "Use uma categoria de receita." : "Use uma categoria de despesa.");
        return Build(businessId, operationalUnitId, account, direction, MovementOrigin.Manual, amount, date, category?.Id, counterparty, null, description, userId);
    }

    /// <summary>Baixa de parcela(s) de um título: entrada para a receber, saída para a pagar.</summary>
    public static Movement CreateSettlement(Title title, FinancialAccount account, decimal amount, DateTime date, string? description,
        IReadOnlyList<(Guid InstallmentId, decimal Amount)> allocations, Guid? userId)
    {
        var direction = title.Kind == TitleKind.Receivable ? MovementDirection.In : MovementDirection.Out;
        var text = Text.Clip(description, DescriptionMaxLength) ?? (title.Kind == TitleKind.Receivable ? "Recebimento: " : "Pagamento: ") + title.Description;
        var movement = Build(title.BusinessId, title.OperationalUnitId, account, direction, MovementOrigin.Settlement, amount, date,
            title.CategoryId, title.Counterparty, title.Id, text, userId);
        if (Money.Round(allocations.Sum(a => a.Amount)) != movement.Amount)
            throw new FieldValidationException("amount", "A soma das parcelas não fecha com o valor da baixa.");
        foreach (var (installmentId, value) in allocations)
            movement.Allocations.Add(new MovementAllocation(movement.Id, installmentId, Money.Round(value)));
        return movement;
    }

    public bool IsActive => Status == MovementStatus.Active;

    /// <summary>Valor com sinal (entrada +, saída −) para o saldo.</summary>
    public decimal SignedAmount => Direction == MovementDirection.In ? Amount : -Amount;

    public void Update(FinancialAccount account, decimal amount, DateTime date, Category? category, Counterparty? counterparty, string description, Guid? userId)
    {
        if (!IsActive) throw new DomainException("Movimentação estornada não pode ser editada.");
        if (Origin != MovementOrigin.Manual) throw new DomainException("Baixas de título não são editadas: estorne e faça a baixa de novo.");
        if (category is not null && category.Kind != (Direction == MovementDirection.In ? CategoryKind.Income : CategoryKind.Expense))
            throw new FieldValidationException("categoryId", Direction == MovementDirection.In ? "Use uma categoria de receita." : "Use uma categoria de despesa.");
        EnsureAccount(account);
        AccountId      = account.Id;
        Amount         = RequireAmount(amount);
        Date           = CalendarDate.Normalize(date);
        CategoryId     = category?.Id;
        CounterpartyId = counterparty?.Id;
        ClientId       = counterparty?.ClientId;
        Description    = RequireDescription(description);
        Touched(userId);
    }

    public void Reverse(string? reason, Guid? userId)
    {
        if (!IsActive) throw new DomainException("Esta movimentação já foi estornada.");
        Status           = MovementStatus.Reversed;
        ReversedAt       = DateTime.UtcNow;
        ReversedByUserId = userId;
        ReversalReason   = Text.Clip(reason, ReasonMaxLength);
        Touched(userId);
    }

    private static Movement Build(Guid businessId, Guid operationalUnitId, FinancialAccount account, MovementDirection direction, MovementOrigin origin,
        decimal amount, DateTime date, Guid? categoryId, Counterparty? counterparty, Guid? titleId, string description, Guid? userId)
    {
        EnsureAccount(account);
        if (account.BusinessId != businessId) throw new NotFoundException("Conta não encontrada.");
        var movement = new Movement
        {
            Id                = Guid.NewGuid(),
            BusinessId        = businessId,
            OperationalUnitId = operationalUnitId,
            AccountId         = account.Id,
            Direction         = direction,
            Origin            = origin,
            Amount            = RequireAmount(amount),
            Date              = CalendarDate.Normalize(date),
            CategoryId        = categoryId,
            CounterpartyId    = counterparty?.Id,
            ClientId          = counterparty?.ClientId,
            TitleId           = titleId,
            Description       = RequireDescription(description),
            Status            = MovementStatus.Active,
        };
        movement.Created(userId);
        return movement;
    }

    private static void EnsureAccount(FinancialAccount account)
    {
        if (!account.IsActive) throw new FieldValidationException("accountId", "Esta conta foi desativada.");
    }

    private static decimal RequireAmount(decimal amount)
    {
        var value = Money.Round(amount);
        return value > 0 ? value : throw new FieldValidationException("amount", "Informe um valor maior que zero.");
    }

    private static string RequireDescription(string description) =>
        Text.Clip(description, DescriptionMaxLength) ?? throw new FieldValidationException("description", "Informe a descrição.");
}

/// <summary>Quanto de uma movimentação abateu de cada parcela.</summary>
public class MovementAllocation
{
    public Guid MovementId { get; private set; }
    public Guid InstallmentId { get; private set; }
    public decimal Amount { get; private set; }

    private MovementAllocation() { }

    public MovementAllocation(Guid movementId, Guid installmentId, decimal amount)
    {
        MovementId    = movementId;
        InstallmentId = installmentId;
        Amount        = amount;
    }
}
