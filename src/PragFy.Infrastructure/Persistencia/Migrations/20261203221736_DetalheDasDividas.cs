using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DetalheDasDividas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "parcelas_pagas",
                table: "dividas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "parcelas_total",
                table: "dividas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "fechamento_estimado",
                table: "contas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "fechamento_fatura",
                table: "contas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "vencimento_fatura",
                table: "contas",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "parcelas_pagas",
                table: "dividas");

            migrationBuilder.DropColumn(
                name: "parcelas_total",
                table: "dividas");

            migrationBuilder.DropColumn(
                name: "fechamento_estimado",
                table: "contas");

            migrationBuilder.DropColumn(
                name: "fechamento_fatura",
                table: "contas");

            migrationBuilder.DropColumn(
                name: "vencimento_fatura",
                table: "contas");
        }
    }
}
