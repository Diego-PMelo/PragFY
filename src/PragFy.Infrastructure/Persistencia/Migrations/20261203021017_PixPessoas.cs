using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PixPessoas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "investimentos",
                column: "nome",
                value: "Investimentos e caixinhas");

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "outrasrec",
                column: "ordem",
                value: 7);

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "outros",
                column: "ordem",
                value: 27);

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "de-pessoas", "#0d9488", null, "bi-people", "Transferências de pessoas", 6, "Receita" },
                    { "para-pessoas", "#0d9488", "ajustavel", "bi-people", "Transferências para pessoas", 26, "Despesa" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "de-pessoas");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "para-pessoas");

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "investimentos",
                column: "nome",
                value: "Aplicações e resgates");

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "outrasrec",
                column: "ordem",
                value: 6);

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "outros",
                column: "ordem",
                value: 25);
        }
    }
}
