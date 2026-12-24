using ArkaPro.Financial.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Financial.Infrastructure.Persistence;

/// <summary>
/// Mapa único entidade (inglês, API) → banco (pt-BR, MAIÚSCULAS), no mesmo padrão do
/// arkapro-api e dos outros serviços: CD_ identificador, DSC_ texto descritivo, DT_ data.
/// Toda entidade e propriedade mapeada pelo EF PRECISA estar aqui, senão a API não sobe.
/// </summary>
public static class DatabaseNames
{
    private static readonly Dictionary<string, string> Audit = new()
    {
        ["CreatedAt"]       = "DT_CRIACAO",
        ["CreatedByUserId"] = "CD_USUARIO_CRIACAO",
        ["UpdatedAt"]       = "DT_ATUALIZACAO",
        ["UpdatedByUserId"] = "CD_USUARIO_ATUALIZACAO",
        ["BusinessId"]      = "CD_EMPRESA",
        ["OperationalUnitId"] = "CD_UNIDADE_OPERACIONAL",
        ["ClientId"]        = "CD_CLIENTE",
    };

    private static readonly Dictionary<Type, (string Table, Dictionary<string, string> Columns)> Map = new()
    {
        [typeof(FinancialAccount)] = ("CONTA_FINANCEIRA", new()
        {
            ["Id"]             = "CD_CONTA_FINANCEIRA",
            ["Name"]           = "NOME",
            ["Type"]           = "TIPO",
            ["OpeningBalance"] = "SALDO_INICIAL",
            ["IsDefault"]      = "PADRAO",
            ["IsActive"]       = "ATIVO",
        }),
        [typeof(Category)] = ("CATEGORIA_FINANCEIRA", new()
        {
            ["Id"]        = "CD_CATEGORIA_FINANCEIRA",
            ["Name"]      = "NOME",
            ["Kind"]      = "TIPO",
            ["SystemKey"] = "CHAVE_SISTEMA",
            ["IsActive"]  = "ATIVO",
        }),
        [typeof(Counterparty)] = ("CONTRAPARTE", new()
        {
            ["Id"]       = "CD_CONTRAPARTE",
            ["Type"]     = "TIPO",
            ["Name"]     = "NOME",
            ["Document"] = "DOCUMENTO",
            ["Email"]    = "EMAIL",
            ["Phone"]    = "TELEFONE",
            ["Notes"]    = "DSC_OBSERVACAO",
            ["IsActive"] = "ATIVO",
        }),
        [typeof(Title)] = ("TITULO", new()
        {
            ["Id"]              = "CD_TITULO",
            ["Kind"]            = "TIPO",
            ["Origin"]          = "ORIGEM",
            ["OriginId"]        = "CD_ORIGEM",
            ["OriginVersionId"] = "CD_VERSAO_ORIGEM",
            ["OriginReference"] = "REFERENCIA_ORIGEM",
            ["CounterpartyId"]  = "CD_CONTRAPARTE",
            ["CategoryId"]      = "CD_CATEGORIA_FINANCEIRA",
            ["Description"]     = "DSC_DESCRICAO",
            ["TotalAmount"]     = "VALOR_TOTAL",
            ["PaidAmount"]      = "VALOR_PAGO",
            ["Status"]          = "STATUS",
            ["IssueDate"]       = "DT_EMISSAO",
            ["CanceledAt"]      = "DT_CANCELAMENTO",
            ["Version"]         = "xmin",
        }),
        [typeof(Installment)] = ("TITULO_PARCELA", new()
        {
            ["Id"]          = "CD_TITULO_PARCELA",
            ["TitleId"]     = "CD_TITULO",
            ["Number"]      = "NUMERO",
            ["DueDate"]     = "DT_VENCIMENTO",
            ["Amount"]      = "VALOR",
            ["PaidAmount"]  = "VALOR_PAGO",
            ["Status"]      = "STATUS",
            ["Description"] = "DSC_DESCRICAO",
            ["PaidAt"]      = "DT_PAGAMENTO",
        }),
        [typeof(TitleItem)] = ("TITULO_ITEM", new()
        {
            ["Id"]          = "CD_TITULO_ITEM",
            ["TitleId"]     = "CD_TITULO",
            ["SortOrder"]   = "ORDEM",
            ["Description"] = "DSC_DESCRICAO",
            ["Quantity"]    = "QUANTIDADE",
            ["UnitPrice"]   = "VALOR_UNITARIO",
            ["Total"]       = "VALOR_TOTAL",
            ["ReferenceId"] = "CD_REFERENCIA",
        }),
        [typeof(Movement)] = ("MOVIMENTACAO", new()
        {
            ["Id"]               = "CD_MOVIMENTACAO",
            ["AccountId"]        = "CD_CONTA_FINANCEIRA",
            ["Direction"]        = "SENTIDO",
            ["Origin"]           = "ORIGEM",
            ["Amount"]           = "VALOR",
            ["Date"]             = "DT_MOVIMENTACAO",
            ["CategoryId"]       = "CD_CATEGORIA_FINANCEIRA",
            ["CounterpartyId"]   = "CD_CONTRAPARTE",
            ["TitleId"]          = "CD_TITULO",
            ["Description"]      = "DSC_DESCRICAO",
            ["Status"]           = "STATUS",
            ["ReversedAt"]       = "DT_ESTORNO",
            ["ReversedByUserId"] = "CD_USUARIO_ESTORNO",
            ["ReversalReason"]   = "DSC_MOTIVO_ESTORNO",
        }),
        [typeof(MovementAllocation)] = ("MOVIMENTACAO_ALOCACAO", new()
        {
            ["MovementId"]    = "CD_MOVIMENTACAO",
            ["InstallmentId"] = "CD_TITULO_PARCELA",
            ["Amount"]        = "VALOR",
        }),
        [typeof(ModuleState)] = ("MODULO_EMPRESA", new()
        {
            ["Enabled"]   = "ATIVO",
            ["CheckedAt"] = "DT_CONSULTA",
        }),
    };

    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            if (!Map.TryGetValue(entity.ClrType, out var names))
                throw new InvalidOperationException($"Entidade '{entity.ClrType.Name}' sem nome de tabela em {nameof(DatabaseNames)}.");

            entity.SetTableName(names.Table);

            foreach (var property in entity.GetProperties())
            {
                if (!names.Columns.TryGetValue(property.Name, out var column) && !Audit.TryGetValue(property.Name, out column))
                    throw new InvalidOperationException($"Propriedade '{entity.ClrType.Name}.{property.Name}' sem nome de coluna em {nameof(DatabaseNames)}.");
                property.SetColumnName(column);
            }
        }

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var table = entity.GetTableName()!;
            foreach (var key in entity.GetKeys().Where(k => k.IsPrimaryKey()))
                key.SetName($"PK_{table}");
            foreach (var fk in entity.GetForeignKeys())
                fk.SetConstraintName($"FK_{table}_{string.Join("_", fk.Properties.Select(p => p.GetColumnName()))}");
            foreach (var index in entity.GetIndexes())
                index.SetDatabaseName($"{(index.IsUnique ? "UK" : "IX")}_{table}_{string.Join("_", IndexColumns(index.Properties.Select(p => p.GetColumnName())))}");

            var tooLong = entity.GetKeys().Select(k => k.GetName())
                .Concat(entity.GetForeignKeys().Select(fk => fk.GetConstraintName()))
                .Concat(entity.GetIndexes().Select(i => i.GetDatabaseName()))
                .Append(table)
                .FirstOrDefault(n => n is not null && n.Length > 63);
            if (tooLong is not null)
                throw new InvalidOperationException($"Nome '{tooLong}' passa de 63 caracteres (limite do PostgreSQL).");
        }
    }

    /// <summary>Nome curto da coluna em índices (limite de 63 caracteres): sem CD_, UNIDADE_OPERACIONAL → UNIDADE.</summary>
    /// <remarks>Se o nome curto repetir outra coluna do índice (ORIGEM e CD_ORIGEM), fica o nome inteiro.</remarks>
    private static IEnumerable<string> IndexColumns(IEnumerable<string> columns)
    {
        var all = columns.ToList();
        foreach (var column in all)
        {
            var shortName = (column.StartsWith("CD_") ? column[3..] : column).Replace("UNIDADE_OPERACIONAL", "UNIDADE");
            yield return shortName != column && all.Contains(shortName) ? column : shortName;
        }
    }
}
