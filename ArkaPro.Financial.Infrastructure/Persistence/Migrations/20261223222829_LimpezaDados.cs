using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArkaPro.Financial.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Apaga todos os dados do financeiro (o módulo vai ser reconstruído aos poucos).
    /// Mantém as tabelas e o histórico de migrations. Roda uma vez só.
    /// As categorias padrão e a conta Caixa são criadas de novo no primeiro acesso de cada empresa.
    /// </summary>
    public partial class LimpezaDados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                TRUNCATE TABLE
                    "MOVIMENTACAO_ALOCACAO",
                    "MOVIMENTACAO",
                    "TITULO_ITEM",
                    "TITULO_PARCELA",
                    "TITULO",
                    "CONTRAPARTE",
                    "CATEGORIA_FINANCEIRA",
                    "CONTA_FINANCEIRA",
                    "MODULO_EMPRESA";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Dados apagados não voltam.
        }
    }
}
