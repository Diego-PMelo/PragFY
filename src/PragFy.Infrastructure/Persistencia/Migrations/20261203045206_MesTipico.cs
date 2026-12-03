using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class MesTipico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "so_desta_vez",
                table: "transacoes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "regras_natureza",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    chave_grupo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    direcao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    natureza = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_regras_natureza", x => x.id);
                    table.ForeignKey(
                        name: "fk_regras_natureza_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "ferias-13", "#16a34a", null, "bi-sun", "Férias e 13º", 8, "Receita" },
                    { "fgts", "#0f766e", null, "bi-piggy-bank", "FGTS", 9, "Receita" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_regras_natureza_usuario_id_chave_grupo_direcao",
                table: "regras_natureza",
                columns: new[] { "usuario_id", "chave_grupo", "direcao" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "regras_natureza");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "ferias-13");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "fgts");

            migrationBuilder.DropColumn(
                name: "so_desta_vez",
                table: "transacoes");
        }
    }
}
