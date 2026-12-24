namespace ArkaPro.Financial.Domain;

/// <summary>Onde o dinheiro fica.</summary>
public enum FinancialAccountType
{
    Cash,
    Bank,
    DigitalWallet,
    Card,
    Other,
}

/// <summary>Categoria de receita ou de despesa.</summary>
public enum CategoryKind
{
    Income,
    Expense,
}

/// <summary>Com quem se negocia: cliente do app, fornecedor ou outro.</summary>
public enum CounterpartyType
{
    Client,
    Supplier,
    Other,
}

/// <summary>Conta a receber ou a pagar.</summary>
public enum TitleKind
{
    Receivable,
    Payable,
}

/// <summary>De onde o título veio. Orçamento = gerado sozinho na aprovação.</summary>
public enum TitleOrigin
{
    Manual,
    Budget,
    Sale,
    Purchase,
}

/// <summary>Situação do título (vencido é calculado na leitura, pelas parcelas).</summary>
public enum TitleStatus
{
    Open,
    Partial,
    Paid,
    Canceled,
}

/// <summary>Situação da parcela.</summary>
public enum InstallmentStatus
{
    Open,
    Partial,
    Paid,
    Canceled,
}

/// <summary>Entrada ou saída de dinheiro.</summary>
public enum MovementDirection
{
    In,
    Out,
}

/// <summary>
/// Como a movimentação nasceu: lançada à mão, baixa de parcela ou pagamento online
/// (gateway, numa próxima fase).
/// </summary>
public enum MovementOrigin
{
    Manual,
    Settlement,
    Online,
}

/// <summary>Estornada = não conta mais no saldo nem nas parcelas (fica no histórico).</summary>
public enum MovementStatus
{
    Active,
    Reversed,
}

/// <summary>Forma de pagamento do orçamento (mesmos valores do arkapro-api).</summary>
public enum BudgetPaymentType
{
    /// <summary>% de entrada; o restante na conclusão (100 = à vista).</summary>
    Percentage,
    /// <summary>Número de parcelas iguais.</summary>
    Installments,
    /// <summary>Sinal em R$; o restante na conclusão.</summary>
    DownPayment,
}
