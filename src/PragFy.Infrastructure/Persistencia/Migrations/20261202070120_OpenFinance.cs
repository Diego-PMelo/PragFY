using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class OpenFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                table: "categorias",
                type: "character varying(15)",
                maxLength: 15,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10);

            migrationBuilder.CreateTable(
                name: "conexoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    item_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    banco = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    cor_banco = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status_execucao = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    atualizado_no_banco_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    autorizacao_expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sincronizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    erro_sincronizacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conexoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_conexoes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notificacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    texto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    link = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    lida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notificacoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_notificacoes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "regras_categoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    chave_descricao = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    direcao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    categoria_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_regras_categoria", x => x.id);
                    table.ForeignKey(
                        name: "fk_regras_categoria_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_regras_categoria_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "contas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    conexao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id_externo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    numero = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    saldo = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    limite_credito = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    cheque_especial_usado = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contas", x => x.id);
                    table.ForeignKey(
                        name: "fk_contas_conexoes_conexao_id",
                        column: x => x.conexao_id,
                        principalTable: "conexoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "dividas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    conexao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id_externo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nome = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    saldo = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    taxa_mensal = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    parcelas_restantes = table.Column<int>(type: "integer", nullable: true),
                    atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dividas", x => x.id);
                    table.ForeignKey(
                        name: "fk_dividas_conexoes_conexao_id",
                        column: x => x.conexao_id,
                        principalTable: "conexoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "transacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id_externo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    descricao = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    descricao_original = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    valor = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    direcao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    confirmada = table.Column<bool>(type: "boolean", nullable: false),
                    categoria_agregador = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    categoria_agregador_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    categoria_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    origem_categoria = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    chave_descricao = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transacoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_transacoes_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transacoes_contas_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "entre-contas", "#64748b", null, "bi-arrow-left-right", "Entre suas contas", 60, "Transferencia" },
                    { "fatura-cartao", "#64748b", null, "bi-credit-card-2-back", "Pagamento da fatura", 61, "Transferencia" },
                    { "investimentos", "#64748b", null, "bi-safe", "Aplicações e resgates", 62, "Transferencia" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_conexoes_usuario_id_item_id",
                table: "conexoes",
                columns: new[] { "usuario_id", "item_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_contas_conexao_id_id_externo",
                table: "contas",
                columns: new[] { "conexao_id", "id_externo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_contas_usuario_id",
                table: "contas",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_dividas_conexao_id_id_externo",
                table: "dividas",
                columns: new[] { "conexao_id", "id_externo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_dividas_usuario_id",
                table: "dividas",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_notificacoes_usuario_id_lida_em",
                table: "notificacoes",
                columns: new[] { "usuario_id", "lida_em" });

            migrationBuilder.CreateIndex(
                name: "ix_regras_categoria_categoria_id",
                table: "regras_categoria",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_regras_categoria_usuario_id_chave_descricao_direcao",
                table: "regras_categoria",
                columns: new[] { "usuario_id", "chave_descricao", "direcao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_transacoes_categoria_id",
                table: "transacoes",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_transacoes_conta_id_id_externo",
                table: "transacoes",
                columns: new[] { "conta_id", "id_externo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_transacoes_usuario_id_chave_descricao",
                table: "transacoes",
                columns: new[] { "usuario_id", "chave_descricao" });

            migrationBuilder.CreateIndex(
                name: "ix_transacoes_usuario_id_data",
                table: "transacoes",
                columns: new[] { "usuario_id", "data" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dividas");

            migrationBuilder.DropTable(
                name: "notificacoes");

            migrationBuilder.DropTable(
                name: "regras_categoria");

            migrationBuilder.DropTable(
                name: "transacoes");

            migrationBuilder.DropTable(
                name: "contas");

            migrationBuilder.DropTable(
                name: "conexoes");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "entre-contas");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "fatura-cartao");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "investimentos");

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                table: "categorias",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(15)",
                oldMaxLength: 15);
        }
    }
}
