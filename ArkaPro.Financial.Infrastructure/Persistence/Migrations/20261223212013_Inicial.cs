using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArkaPro.Financial.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CATEGORIA_FINANCEIRA",
                columns: table => new
                {
                    CD_CATEGORIA_FINANCEIRA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    NOME = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TIPO = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CHAVE_SISTEMA = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CD_USUARIO_CRIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CD_USUARIO_ATUALIZACAO = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CATEGORIA_FINANCEIRA", x => x.CD_CATEGORIA_FINANCEIRA);
                });

            migrationBuilder.CreateTable(
                name: "CONTA_FINANCEIRA",
                columns: table => new
                {
                    CD_CONTA_FINANCEIRA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    NOME = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TIPO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SALDO_INICIAL = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    PADRAO = table.Column<bool>(type: "boolean", nullable: false),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CD_USUARIO_CRIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CD_USUARIO_ATUALIZACAO = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CONTA_FINANCEIRA", x => x.CD_CONTA_FINANCEIRA);
                });

            migrationBuilder.CreateTable(
                name: "CONTRAPARTE",
                columns: table => new
                {
                    CD_CONTRAPARTE = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    TIPO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CD_CLIENTE = table.Column<Guid>(type: "uuid", nullable: true),
                    NOME = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DOCUMENTO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    EMAIL = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    TELEFONE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    DSC_OBSERVACAO = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CD_USUARIO_CRIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CD_USUARIO_ATUALIZACAO = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CONTRAPARTE", x => x.CD_CONTRAPARTE);
                });

            migrationBuilder.CreateTable(
                name: "MODULO_EMPRESA",
                columns: table => new
                {
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    ATIVO = table.Column<bool>(type: "boolean", nullable: false),
                    DT_CONSULTA = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MODULO_EMPRESA", x => x.CD_EMPRESA);
                });

            migrationBuilder.CreateTable(
                name: "TITULO",
                columns: table => new
                {
                    CD_TITULO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_UNIDADE_OPERACIONAL = table.Column<Guid>(type: "uuid", nullable: false),
                    TIPO = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ORIGEM = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CD_ORIGEM = table.Column<Guid>(type: "uuid", nullable: true),
                    CD_VERSAO_ORIGEM = table.Column<Guid>(type: "uuid", nullable: true),
                    REFERENCIA_ORIGEM = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CD_CONTRAPARTE = table.Column<Guid>(type: "uuid", nullable: true),
                    CD_CLIENTE = table.Column<Guid>(type: "uuid", nullable: true),
                    CD_CATEGORIA_FINANCEIRA = table.Column<Guid>(type: "uuid", nullable: true),
                    DSC_DESCRICAO = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    VALOR_TOTAL = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VALOR_PAGO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DT_EMISSAO = table.Column<DateTime>(type: "date", nullable: false),
                    DT_CANCELAMENTO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CD_USUARIO_CRIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CD_USUARIO_ATUALIZACAO = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TITULO", x => x.CD_TITULO);
                    table.ForeignKey(
                        name: "FK_TITULO_CD_CATEGORIA_FINANCEIRA",
                        column: x => x.CD_CATEGORIA_FINANCEIRA,
                        principalTable: "CATEGORIA_FINANCEIRA",
                        principalColumn: "CD_CATEGORIA_FINANCEIRA",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TITULO_CD_CONTRAPARTE",
                        column: x => x.CD_CONTRAPARTE,
                        principalTable: "CONTRAPARTE",
                        principalColumn: "CD_CONTRAPARTE",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MOVIMENTACAO",
                columns: table => new
                {
                    CD_MOVIMENTACAO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_EMPRESA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_UNIDADE_OPERACIONAL = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_CONTA_FINANCEIRA = table.Column<Guid>(type: "uuid", nullable: false),
                    SENTIDO = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ORIGEM = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VALOR = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    DT_MOVIMENTACAO = table.Column<DateTime>(type: "date", nullable: false),
                    CD_CATEGORIA_FINANCEIRA = table.Column<Guid>(type: "uuid", nullable: true),
                    CD_CONTRAPARTE = table.Column<Guid>(type: "uuid", nullable: true),
                    CD_CLIENTE = table.Column<Guid>(type: "uuid", nullable: true),
                    CD_TITULO = table.Column<Guid>(type: "uuid", nullable: true),
                    DSC_DESCRICAO = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DT_ESTORNO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CD_USUARIO_ESTORNO = table.Column<Guid>(type: "uuid", nullable: true),
                    DSC_MOTIVO_ESTORNO = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DT_CRIACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CD_USUARIO_CRIACAO = table.Column<Guid>(type: "uuid", nullable: true),
                    DT_ATUALIZACAO = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CD_USUARIO_ATUALIZACAO = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MOVIMENTACAO", x => x.CD_MOVIMENTACAO);
                    table.ForeignKey(
                        name: "FK_MOVIMENTACAO_CD_CATEGORIA_FINANCEIRA",
                        column: x => x.CD_CATEGORIA_FINANCEIRA,
                        principalTable: "CATEGORIA_FINANCEIRA",
                        principalColumn: "CD_CATEGORIA_FINANCEIRA",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MOVIMENTACAO_CD_CONTA_FINANCEIRA",
                        column: x => x.CD_CONTA_FINANCEIRA,
                        principalTable: "CONTA_FINANCEIRA",
                        principalColumn: "CD_CONTA_FINANCEIRA",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MOVIMENTACAO_CD_CONTRAPARTE",
                        column: x => x.CD_CONTRAPARTE,
                        principalTable: "CONTRAPARTE",
                        principalColumn: "CD_CONTRAPARTE",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MOVIMENTACAO_CD_TITULO",
                        column: x => x.CD_TITULO,
                        principalTable: "TITULO",
                        principalColumn: "CD_TITULO",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TITULO_ITEM",
                columns: table => new
                {
                    CD_TITULO_ITEM = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_TITULO = table.Column<Guid>(type: "uuid", nullable: false),
                    ORDEM = table.Column<int>(type: "integer", nullable: false),
                    DSC_DESCRICAO = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    QUANTIDADE = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    VALOR_UNITARIO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VALOR_TOTAL = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CD_REFERENCIA = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TITULO_ITEM", x => x.CD_TITULO_ITEM);
                    table.ForeignKey(
                        name: "FK_TITULO_ITEM_CD_TITULO",
                        column: x => x.CD_TITULO,
                        principalTable: "TITULO",
                        principalColumn: "CD_TITULO",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TITULO_PARCELA",
                columns: table => new
                {
                    CD_TITULO_PARCELA = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_TITULO = table.Column<Guid>(type: "uuid", nullable: false),
                    NUMERO = table.Column<int>(type: "integer", nullable: false),
                    DT_VENCIMENTO = table.Column<DateTime>(type: "date", nullable: false),
                    VALOR = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    VALOR_PAGO = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    STATUS = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DSC_DESCRICAO = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    DT_PAGAMENTO = table.Column<DateTime>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TITULO_PARCELA", x => x.CD_TITULO_PARCELA);
                    table.ForeignKey(
                        name: "FK_TITULO_PARCELA_CD_TITULO",
                        column: x => x.CD_TITULO,
                        principalTable: "TITULO",
                        principalColumn: "CD_TITULO",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MOVIMENTACAO_ALOCACAO",
                columns: table => new
                {
                    CD_MOVIMENTACAO = table.Column<Guid>(type: "uuid", nullable: false),
                    CD_TITULO_PARCELA = table.Column<Guid>(type: "uuid", nullable: false),
                    VALOR = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MOVIMENTACAO_ALOCACAO", x => new { x.CD_MOVIMENTACAO, x.CD_TITULO_PARCELA });
                    table.ForeignKey(
                        name: "FK_MOVIMENTACAO_ALOCACAO_CD_MOVIMENTACAO",
                        column: x => x.CD_MOVIMENTACAO,
                        principalTable: "MOVIMENTACAO",
                        principalColumn: "CD_MOVIMENTACAO",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MOVIMENTACAO_ALOCACAO_CD_TITULO_PARCELA",
                        column: x => x.CD_TITULO_PARCELA,
                        principalTable: "TITULO_PARCELA",
                        principalColumn: "CD_TITULO_PARCELA",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CATEGORIA_FINANCEIRA_EMPRESA_TIPO_NOME",
                table: "CATEGORIA_FINANCEIRA",
                columns: new[] { "CD_EMPRESA", "TIPO", "NOME" });

            migrationBuilder.CreateIndex(
                name: "UK_CATEGORIA_FINANCEIRA_EMPRESA_CHAVE_SISTEMA",
                table: "CATEGORIA_FINANCEIRA",
                columns: new[] { "CD_EMPRESA", "CHAVE_SISTEMA" },
                unique: true,
                filter: "\"CHAVE_SISTEMA\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CONTA_FINANCEIRA_EMPRESA",
                table: "CONTA_FINANCEIRA",
                column: "CD_EMPRESA");

            migrationBuilder.CreateIndex(
                name: "UK_CONTA_FINANCEIRA_EMPRESA_PADRAO",
                table: "CONTA_FINANCEIRA",
                columns: new[] { "CD_EMPRESA", "PADRAO" },
                unique: true,
                filter: "\"PADRAO\"");

            migrationBuilder.CreateIndex(
                name: "IX_CONTRAPARTE_EMPRESA_TIPO",
                table: "CONTRAPARTE",
                columns: new[] { "CD_EMPRESA", "TIPO" });

            migrationBuilder.CreateIndex(
                name: "UK_CONTRAPARTE_EMPRESA_CLIENTE",
                table: "CONTRAPARTE",
                columns: new[] { "CD_EMPRESA", "CD_CLIENTE" },
                unique: true,
                filter: "\"CD_CLIENTE\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_CATEGORIA_FINANCEIRA",
                table: "MOVIMENTACAO",
                column: "CD_CATEGORIA_FINANCEIRA");

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_CONTA_FINANCEIRA",
                table: "MOVIMENTACAO",
                column: "CD_CONTA_FINANCEIRA");

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_CONTRAPARTE",
                table: "MOVIMENTACAO",
                column: "CD_CONTRAPARTE");

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_EMPRESA_CLIENTE",
                table: "MOVIMENTACAO",
                columns: new[] { "CD_EMPRESA", "CD_CLIENTE" });

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_EMPRESA_UNIDADE_DT_MOVIMENTACAO",
                table: "MOVIMENTACAO",
                columns: new[] { "CD_EMPRESA", "CD_UNIDADE_OPERACIONAL", "DT_MOVIMENTACAO" });

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_TITULO",
                table: "MOVIMENTACAO",
                column: "CD_TITULO");

            migrationBuilder.CreateIndex(
                name: "IX_MOVIMENTACAO_ALOCACAO_TITULO_PARCELA",
                table: "MOVIMENTACAO_ALOCACAO",
                column: "CD_TITULO_PARCELA");

            migrationBuilder.CreateIndex(
                name: "IX_TITULO_CATEGORIA_FINANCEIRA",
                table: "TITULO",
                column: "CD_CATEGORIA_FINANCEIRA");

            migrationBuilder.CreateIndex(
                name: "IX_TITULO_CONTRAPARTE",
                table: "TITULO",
                column: "CD_CONTRAPARTE");

            migrationBuilder.CreateIndex(
                name: "IX_TITULO_EMPRESA_CLIENTE",
                table: "TITULO",
                columns: new[] { "CD_EMPRESA", "CD_CLIENTE" });

            migrationBuilder.CreateIndex(
                name: "IX_TITULO_EMPRESA_UNIDADE_TIPO_STATUS",
                table: "TITULO",
                columns: new[] { "CD_EMPRESA", "CD_UNIDADE_OPERACIONAL", "TIPO", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "UK_TITULO_EMPRESA_ORIGEM_CD_ORIGEM",
                table: "TITULO",
                columns: new[] { "CD_EMPRESA", "ORIGEM", "CD_ORIGEM" },
                unique: true,
                filter: "\"CD_ORIGEM\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TITULO_ITEM_TITULO",
                table: "TITULO_ITEM",
                column: "CD_TITULO");

            migrationBuilder.CreateIndex(
                name: "IX_TITULO_PARCELA_STATUS_DT_VENCIMENTO",
                table: "TITULO_PARCELA",
                columns: new[] { "STATUS", "DT_VENCIMENTO" });

            migrationBuilder.CreateIndex(
                name: "UK_TITULO_PARCELA_TITULO_NUMERO",
                table: "TITULO_PARCELA",
                columns: new[] { "CD_TITULO", "NUMERO" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MODULO_EMPRESA");

            migrationBuilder.DropTable(
                name: "MOVIMENTACAO_ALOCACAO");

            migrationBuilder.DropTable(
                name: "TITULO_ITEM");

            migrationBuilder.DropTable(
                name: "MOVIMENTACAO");

            migrationBuilder.DropTable(
                name: "TITULO_PARCELA");

            migrationBuilder.DropTable(
                name: "CONTA_FINANCEIRA");

            migrationBuilder.DropTable(
                name: "TITULO");

            migrationBuilder.DropTable(
                name: "CATEGORIA_FINANCEIRA");

            migrationBuilder.DropTable(
                name: "CONTRAPARTE");
        }
    }
}
