using ArkaPro.Financial.Domain;

namespace ArkaPro.Financial.Application.Contracts;

/// <summary>Quem está pedindo: usuário e empresa do token + unidade do header X-Operational-Unit-Id.</summary>
public sealed record UserContext(Guid UserId, Guid BusinessId, Guid OperationalUnitId);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

// ── Contas ───────────────────────────────────────────────────────────────────
public sealed record AccountRequest(string Name, FinancialAccountType Type, decimal OpeningBalance, bool IsDefault);
public sealed record AccountView(Guid Id, string Name, FinancialAccountType Type, decimal OpeningBalance, decimal Balance, bool IsDefault, bool IsActive);

// ── Categorias ───────────────────────────────────────────────────────────────
public sealed record CategoryRequest(string Name, CategoryKind Kind);
public sealed record CategoryView(Guid Id, string Name, CategoryKind Kind, bool IsSystem, bool IsActive);

// ── Contrapartes ─────────────────────────────────────────────────────────────
public sealed record CounterpartyRequest(string Name, CounterpartyType Type, string? Document, string? Email, string? Phone, string? Notes);
public sealed record CounterpartyView(Guid Id, CounterpartyType Type, Guid? ClientId, string Name, string? Document, string? Email, string? Phone, string? Notes, bool IsActive);

// ── Títulos ──────────────────────────────────────────────────────────────────
public sealed record InstallmentInput(DateTime DueDate, decimal Amount, string? Description);

/// <summary>
/// Título manual. Parcelas: lista explícita OU total + quantidade + 1º vencimento (a cada 30 dias).
/// Contraparte: id de uma contraparte daqui OU clientId do app (vira contraparte cliente).
/// </summary>
public sealed record TitleRequest(
    TitleKind Kind,
    string Description,
    Guid? CategoryId,
    Guid? CounterpartyId,
    Guid? ClientId,
    DateTime? IssueDate,
    List<InstallmentInput>? Installments,
    decimal? TotalAmount,
    int? InstallmentCount,
    DateTime? FirstDueDate);

public sealed record TitleUpdateRequest(string Description, Guid? CategoryId, Guid? CounterpartyId, Guid? ClientId, List<InstallmentInput>? OpenInstallments);

public sealed record TitleFilter(TitleKind? Kind, string? Status, DateTime? DueFrom, DateTime? DueTo, Guid? CounterpartyId, Guid? CategoryId,
    TitleOrigin? Origin, string? Search, int Page = 1, int PageSize = 20);

public sealed record TitleSummaryView(
    Guid Id, TitleKind Kind, TitleOrigin Origin, string? OriginReference, Guid? OriginId, string Description,
    Guid? CounterpartyId, string? CounterpartyName, Guid? CategoryId, string? CategoryName,
    decimal TotalAmount, decimal PaidAmount, decimal OpenAmount, TitleStatus Status, bool Overdue,
    DateTime? NextDueDate, int InstallmentCount, DateTime IssueDate, DateTime CreatedAt);

public sealed record TitleListResult(IReadOnlyList<TitleSummaryView> Items, int Total, int Page, int PageSize, decimal TotalOpen, decimal TotalOverdue);

public sealed record InstallmentView(Guid Id, int Number, DateTime DueDate, decimal Amount, decimal PaidAmount, decimal RemainingAmount,
    InstallmentStatus Status, bool Overdue, string? Description, DateTime? PaidAt);

public sealed record TitleItemView(string Description, decimal Quantity, decimal UnitPrice, decimal Total, Guid? ReferenceId);

public sealed record TitleDetailView(
    TitleSummaryView Summary,
    Guid OperationalUnitId,
    Guid? ClientId,
    DateTime? CanceledAt,
    IReadOnlyList<InstallmentView> Installments,
    IReadOnlyList<TitleItemView> Items,
    IReadOnlyList<MovementView> Movements);

/// <summary>Baixa: numa parcela (installmentId) ou, sem ela, das mais antigas em aberto para as mais novas.</summary>
public sealed record SettleRequest(Guid? InstallmentId, decimal Amount, DateTime Date, Guid? AccountId, string? Description);
public sealed record DueDateRequest(DateTime DueDate);
public sealed record CancelRequest(string? Reason);

// ── Movimentações ────────────────────────────────────────────────────────────
public sealed record MovementRequest(MovementDirection Direction, decimal Amount, DateTime Date, Guid? AccountId, Guid? CategoryId,
    Guid? CounterpartyId, Guid? ClientId, string Description);

public sealed record MovementFilter(DateTime? From, DateTime? To, Guid? AccountId, MovementDirection? Direction, Guid? CategoryId,
    MovementStatus? Status, string? Search, int Page = 1, int PageSize = 30);

public sealed record MovementView(
    Guid Id, MovementDirection Direction, MovementOrigin Origin, decimal Amount, DateTime Date,
    Guid AccountId, string? AccountName, Guid? CategoryId, string? CategoryName, Guid? CounterpartyId, string? CounterpartyName,
    Guid? TitleId, string Description, MovementStatus Status, DateTime? ReversedAt, string? ReversalReason, DateTime CreatedAt);

public sealed record MovementListResult(IReadOnlyList<MovementView> Items, int Total, int Page, int PageSize, decimal TotalIn, decimal TotalOut);

public sealed record ReverseRequest(string? Reason);

// ── Painel ───────────────────────────────────────────────────────────────────
public sealed record OpenTotals(decimal Open, decimal Overdue, int OpenCount, int OverdueCount);
public sealed record CashFlowDay(DateTime Date, decimal In, decimal Out);
public sealed record UpcomingInstallment(Guid TitleId, Guid InstallmentId, TitleKind Kind, string Description, string? CounterpartyName,
    DateTime DueDate, decimal Remaining, bool Overdue);

public sealed record FinancialSummary(
    int Year, int Month,
    OpenTotals Receivable,
    OpenTotals Payable,
    decimal ReceivedInMonth,
    decimal PaidInMonth,
    decimal Balance,
    IReadOnlyList<AccountView> Accounts,
    IReadOnlyList<CashFlowDay> CashFlow,
    IReadOnlyList<UpcomingInstallment> Upcoming);

// ── Orçamentos (vindos do arkapro-api) ───────────────────────────────────────
public sealed record BudgetSyncItem(string Description, decimal Quantity, decimal UnitPrice, decimal Total, Guid? ServiceId);

/// <summary>
/// Estado atual do orçamento, mandado pelo arkapro-api sempre que um aprovado muda (e na carga
/// inicial). Idempotente: a mesma versão aplicada de novo não muda nada.
/// </summary>
public sealed record BudgetSyncRequest(
    Guid BusinessId,
    Guid OperationalUnitId,
    Guid BudgetPublicId,
    Guid BudgetVersionId,
    string Number,
    string Status,
    Guid ClientId,
    string ClientName,
    string? ClientDocument,
    string? ClientEmail,
    string? ClientPhone,
    decimal Total,
    decimal? Payment,
    BudgetPaymentType? PaymentType,
    DateTime? DecisionDate,
    string? Description,
    List<BudgetSyncItem>? Items);

public sealed record BudgetSyncResult(Guid? TitleId, string Outcome);
