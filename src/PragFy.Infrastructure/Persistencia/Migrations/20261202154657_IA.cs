using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class IA : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "sugestao_categoria_id",
                table: "transacoes",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sugestao_porque",
                table: "transacoes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "analises_mensais",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    mes = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    texto = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    mudancas = table.Column<List<string>>(type: "text[]", nullable: false),
                    proximo_mes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    gerada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_analises_mensais", x => x.id);
                    table.ForeignKey(
                        name: "fk_analises_mensais_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "economias_sugeridas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    categoria_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    titulo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    detalhe = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    valor_atual = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    economia_mensal = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    dificuldade = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    escolhida = table.Column<bool>(type: "boolean", nullable: false),
                    gerada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_economias_sugeridas", x => x.id);
                    table.ForeignKey(
                        name: "fk_economias_sugeridas_categorias_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categorias",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_economias_sugeridas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "leituras_ia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    conteudo_protegido = table.Column<string>(type: "text", nullable: false),
                    gerada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leituras_ia", x => x.id);
                    table.ForeignKey(
                        name: "fk_leituras_ia_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lotes_analises",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lote_id_externo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    mes = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    concluido = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    concluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lotes_analises", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "uso_ia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    tarefa = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    modelo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    tokens_entrada = table.Column<long>(type: "bigint", nullable: false),
                    tokens_saida = table.Column<long>(type: "bigint", nullable: false),
                    tokens_cache_lidos = table.Column<long>(type: "bigint", nullable: false),
                    tokens_cache_criados = table.Column<long>(type: "bigint", nullable: false),
                    em_lote = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_uso_ia", x => x.id);
                    table.ForeignKey(
                        name: "fk_uso_ia_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_analises_mensais_usuario_id_mes",
                table: "analises_mensais",
                columns: new[] { "usuario_id", "mes" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_economias_sugeridas_categoria_id",
                table: "economias_sugeridas",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_economias_sugeridas_usuario_id_categoria_id",
                table: "economias_sugeridas",
                columns: new[] { "usuario_id", "categoria_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leituras_ia_usuario_id",
                table: "leituras_ia",
                column: "usuario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lotes_analises_lote_id_externo",
                table: "lotes_analises",
                column: "lote_id_externo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_uso_ia_usuario_id_criado_em",
                table: "uso_ia",
                columns: new[] { "usuario_id", "criado_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analises_mensais");

            migrationBuilder.DropTable(
                name: "economias_sugeridas");

            migrationBuilder.DropTable(
                name: "leituras_ia");

            migrationBuilder.DropTable(
                name: "lotes_analises");

            migrationBuilder.DropTable(
                name: "uso_ia");

            migrationBuilder.DropColumn(
                name: "sugestao_categoria_id",
                table: "transacoes");

            migrationBuilder.DropColumn(
                name: "sugestao_porque",
                table: "transacoes");
        }
    }
}
