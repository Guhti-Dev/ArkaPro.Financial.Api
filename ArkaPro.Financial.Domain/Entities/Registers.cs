using ArkaPro.Financial.Domain.Exceptions;

namespace ArkaPro.Financial.Domain.Entities;

/// <summary>Campos de auditoria comuns (quem e quando). Usuário = CD_USUARIO do app (sub do token); nulo = o sistema.</summary>
public abstract class Audited
{
    public DateTime CreatedAt { get; protected set; }
    public Guid? CreatedByUserId { get; protected set; }
    public DateTime? UpdatedAt { get; protected set; }
    public Guid? UpdatedByUserId { get; protected set; }

    protected void Created(Guid? userId)
    {
        CreatedAt       = DateTime.UtcNow;
        CreatedByUserId = userId;
    }

    protected void Touched(Guid? userId)
    {
        UpdatedAt       = DateTime.UtcNow;
        UpdatedByUserId = userId;
    }
}

/// <summary>Onde o dinheiro entra e sai (Caixa, banco, carteira digital…). O saldo é o inicial + as movimentações ativas.</summary>
public class FinancialAccount : Audited
{
    public const int NameMaxLength = 80;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public FinancialAccountType Type { get; private set; }
    public decimal OpeningBalance { get; private set; }
    /// <summary>Conta sugerida nas baixas e lançamentos (uma por empresa).</summary>
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; }

    private FinancialAccount() { }

    public static FinancialAccount Create(Guid businessId, string name, FinancialAccountType type, decimal openingBalance, bool isDefault, Guid? userId)
    {
        var account = new FinancialAccount
        {
            Id             = Guid.NewGuid(),
            BusinessId     = businessId,
            Name           = RequireName(name),
            Type           = type,
            OpeningBalance = Money.Round(openingBalance),
            IsDefault      = isDefault,
            IsActive       = true,
        };
        account.Created(userId);
        return account;
    }

    public void Update(string name, FinancialAccountType type, decimal openingBalance, Guid? userId)
    {
        Name           = RequireName(name);
        Type           = type;
        OpeningBalance = Money.Round(openingBalance);
        Touched(userId);
    }

    public void SetDefault(bool value, Guid? userId)
    {
        IsDefault = value;
        Touched(userId);
    }

    public void Deactivate(Guid? userId)
    {
        IsActive  = false;
        IsDefault = false;
        Touched(userId);
    }

    private static string RequireName(string name) =>
        Text.Clip(name, NameMaxLength) ?? throw new FieldValidationException("name", "Informe o nome da conta.");
}

/// <summary>
/// Categoria de receita ou despesa. As de sistema (<see cref="SystemKey"/>) são criadas sozinhas e
/// não podem ser apagadas: ex. "budget" recebe os títulos dos orçamentos aprovados.
/// </summary>
public class Category : Audited
{
    public const int NameMaxLength = 80;
    public const string BudgetKey = "budget";

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public CategoryKind Kind { get; private set; }
    public string? SystemKey { get; private set; }
    public bool IsActive { get; private set; }

    private Category() { }

    public static Category Create(Guid businessId, string name, CategoryKind kind, string? systemKey, Guid? userId)
    {
        var category = new Category
        {
            Id         = Guid.NewGuid(),
            BusinessId = businessId,
            Name       = RequireName(name),
            Kind       = kind,
            SystemKey  = systemKey,
            IsActive   = true,
        };
        category.Created(userId);
        return category;
    }

    public void Rename(string name, Guid? userId)
    {
        Name = RequireName(name);
        Touched(userId);
    }

    public void Deactivate(Guid? userId)
    {
        if (SystemKey is not null) throw new DomainException("Esta categoria é usada pelo sistema e não pode ser removida.");
        IsActive = false;
        Touched(userId);
    }

    private static string RequireName(string name) =>
        Text.Clip(name, NameMaxLength) ?? throw new FieldValidationException("name", "Informe o nome da categoria.");
}

/// <summary>
/// Com quem se negocia. Cliente do app: <see cref="ClientId"/> = CD_CLIENTE do arkapro-api (um por
/// empresa) e o nome é uma cópia, atualizada a cada orçamento. Fornecedores e outros nascem aqui.
/// </summary>
public class Counterparty : Audited
{
    public const int NameMaxLength = 150;
    public const int DocumentMaxLength = 20;
    public const int EmailMaxLength = 150;
    public const int PhoneMaxLength = 30;
    public const int NotesMaxLength = 500;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public CounterpartyType Type { get; private set; }
    public Guid? ClientId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Document { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; }

    private Counterparty() { }

    public static Counterparty Create(Guid businessId, CounterpartyType type, Guid? clientId, string name,
        string? document, string? email, string? phone, string? notes, Guid? userId)
    {
        if (type == CounterpartyType.Client && clientId is null) throw new DomainException("Cliente sem o id do app.");
        var counterparty = new Counterparty
        {
            Id         = Guid.NewGuid(),
            BusinessId = businessId,
            Type       = type,
            ClientId   = type == CounterpartyType.Client ? clientId : null,
            IsActive   = true,
        };
        counterparty.Set(name, document, email, phone, notes);
        counterparty.Created(userId);
        return counterparty;
    }

    public void Update(string name, string? document, string? email, string? phone, string? notes, Guid? userId)
    {
        Set(name, document, email, phone, notes);
        IsActive = true;
        Touched(userId);
    }

    /// <summary>Cliente do app: só os dados de contato vindos de lá (as anotações daqui ficam).</summary>
    public void RefreshFromApp(string name, string? document, string? email, string? phone)
    {
        Set(name, document ?? Document, email ?? Email, phone ?? Phone, Notes);
        Touched(null);
    }

    public void Deactivate(Guid? userId)
    {
        IsActive = false;
        Touched(userId);
    }

    private void Set(string name, string? document, string? email, string? phone, string? notes)
    {
        Name     = Text.Clip(name, NameMaxLength) ?? throw new FieldValidationException("name", "Informe o nome.");
        Document = Text.Clip(document, DocumentMaxLength);
        Email    = Text.Clip(email, EmailMaxLength);
        Phone    = Text.Clip(phone, PhoneMaxLength);
        Notes    = Text.Clip(notes, NotesMaxLength);
    }
}

/// <summary>
/// Último valor conhecido do módulo Financeiro para a empresa (vindo do painel). Vale quando o
/// painel não responde; sem registro = bloqueado.
/// </summary>
public class ModuleState
{
    public Guid BusinessId { get; private set; }
    public bool Enabled { get; private set; }
    public DateTime CheckedAt { get; private set; }

    private ModuleState() { }

    public static ModuleState Create(Guid businessId, bool enabled) => new() { BusinessId = businessId, Enabled = enabled, CheckedAt = DateTime.UtcNow };

    public void Set(bool enabled)
    {
        Enabled   = enabled;
        CheckedAt = DateTime.UtcNow;
    }
}
