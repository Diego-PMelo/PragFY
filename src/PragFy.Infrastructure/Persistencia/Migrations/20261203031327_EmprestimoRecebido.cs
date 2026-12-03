using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class EmprestimoRecebido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[] { "emprestimo-recebido", "#64748b", null, "bi-cash-coin", "Empréstimo recebido", 63, "Transferencia" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "emprestimo-recebido");
        }
    }
}
