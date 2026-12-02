using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Preferencias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ia_ativada",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "notificacoes_ativadas",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ia_ativada",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "notificacoes_ativadas",
                table: "usuarios");
        }
    }
}
