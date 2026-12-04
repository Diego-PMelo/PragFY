using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DebitoECategoriasProprias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_economias_sugeridas_categorias_categoria_id",
                table: "economias_sugeridas");

            migrationBuilder.DropForeignKey(
                name: "fk_regras_categoria_categorias_categoria_id",
                table: "regras_categoria");

            migrationBuilder.DropForeignKey(
                name: "fk_transacoes_categorias_categoria_id",
                table: "transacoes");

            migrationBuilder.DropIndex(
                name: "ix_transacoes_categoria_id",
                table: "transacoes");

            migrationBuilder.DropIndex(
                name: "ix_regras_categoria_categoria_id",
                table: "regras_categoria");

            migrationBuilder.DropIndex(
                name: "ix_economias_sugeridas_categoria_id",
                table: "economias_sugeridas");

            migrationBuilder.AddColumn<bool>(
                name: "no_cartao",
                table: "transacoes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // A compra no cartão é dívida até a fatura ser paga: marca as que já existem pela conta
            migrationBuilder.Sql("""
                UPDATE transacoes t SET no_cartao = true
                FROM contas c
                WHERE c.id = t.conta_id AND c.tipo = 'Cartao';
                """);

            migrationBuilder.CreateTable(
                name: "categorias_do_usuario",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    nome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    grupo_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    cor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    icone = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categorias_do_usuario", x => x.id);
                    table.ForeignKey(
                        name: "fk_categorias_do_usuario_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categorias_do_usuario_usuario_id_grupo_id",
                table: "categorias_do_usuario",
                columns: new[] { "usuario_id", "grupo_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // As chaves estrangeiras voltam: o que usa uma categoria criada pelo usuário volta para "a classificar"
            migrationBuilder.Sql("""
                UPDATE transacoes SET categoria_id = NULL, origem_categoria = NULL WHERE categoria_id LIKE 'u.%';
                UPDATE transacoes SET sugestao_categoria_id = NULL, sugestao_porque = NULL WHERE sugestao_categoria_id LIKE 'u.%';
                DELETE FROM regras_categoria WHERE categoria_id LIKE 'u.%';
                DELETE FROM economias_sugeridas WHERE categoria_id LIKE 'u.%';
                """);

            migrationBuilder.DropTable(
                name: "categorias_do_usuario");

            migrationBuilder.DropColumn(
                name: "no_cartao",
                table: "transacoes");

            migrationBuilder.CreateIndex(
                name: "ix_transacoes_categoria_id",
                table: "transacoes",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_regras_categoria_categoria_id",
                table: "regras_categoria",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "ix_economias_sugeridas_categoria_id",
                table: "economias_sugeridas",
                column: "categoria_id");

            migrationBuilder.AddForeignKey(
                name: "fk_economias_sugeridas_categorias_categoria_id",
                table: "economias_sugeridas",
                column: "categoria_id",
                principalTable: "categorias",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_regras_categoria_categorias_categoria_id",
                table: "regras_categoria",
                column: "categoria_id",
                principalTable: "categorias",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_transacoes_categorias_categoria_id",
                table: "transacoes",
                column: "categoria_id",
                principalTable: "categorias",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
