using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PixTedEmprestimo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "contraparte",
                table: "transacoes",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "meio_de_pagamento",
                table: "transacoes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "data_contratacao",
                table: "dividas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "valor_contratado",
                table: "dividas",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "versao_dos_dados",
                table: "conexoes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "emprestimo-recebido",
                columns: new[] { "nome", "ordem", "tipo" },
                values: new object[] { "Empréstimo", 11, "Receita" });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "fgts",
                columns: new[] { "nome", "ordem" },
                values: new object[] { "Saque-aniversário (FGTS)", 10 });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "decimo-terceiro", "#15803d", null, "bi-gift", "13º salário", 9, "Receita" },
                    { "ferias", "#16a34a", null, "bi-sun", "Férias", 8, "Receita" },
                    { "pix-entrada", "#0d9488", null, "bi-qr-code", "Transações (PIX)", 5, "Receita" },
                    { "ted-entrada", "#0f766e", null, "bi-send", "Transações (TED)", 6, "Receita" }
                });

            migrationBuilder.InsertData(
                table: "grupos",
                columns: new[] { "id", "cor", "descricao", "nome", "ordem" },
                values: new object[] { "transacoes", "#0d9488", "Pix e TED, para pessoas e empresas.", "Transações", 6 });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "pix-saida", "#0d9488", "transacoes", "bi-qr-code", "Transações (PIX)", 55, "Despesa" },
                    { "ted-saida", "#0f766e", "transacoes", "bi-send", "Transações (TED)", 56, "Despesa" }
                });

            // As transações, as regras e as sugestões que usavam as categorias que saíram passam para as novas.
            // As automáticas são reclassificadas na próxima sincronização (que busca o período todo de novo).
            migrationBuilder.Sql("""
                UPDATE transacoes SET categoria_id = 'pix-saida' WHERE categoria_id = 'para-pessoas';
                UPDATE transacoes SET categoria_id = 'pix-entrada' WHERE categoria_id = 'de-pessoas';
                UPDATE transacoes SET categoria_id = 'ferias' WHERE categoria_id = 'ferias-13';
                UPDATE transacoes SET sugestao_categoria_id = NULL, sugestao_porque = NULL
                    WHERE sugestao_categoria_id IN ('para-pessoas', 'de-pessoas', 'ferias-13');
                UPDATE regras_categoria SET categoria_id = 'pix-saida' WHERE categoria_id = 'para-pessoas';
                UPDATE regras_categoria SET categoria_id = 'pix-entrada' WHERE categoria_id = 'de-pessoas';
                UPDATE regras_categoria SET categoria_id = 'ferias' WHERE categoria_id = 'ferias-13';
                UPDATE economias_sugeridas SET categoria_id = 'pix-saida' WHERE categoria_id = 'para-pessoas';
                """);

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "de-pessoas");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "ferias-13");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "para-pessoas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "de-pessoas", "#0d9488", null, "bi-people", "Transferências de pessoas", 6, "Receita" },
                    { "ferias-13", "#16a34a", null, "bi-sun", "Férias e 13º", 8, "Receita" },
                    { "para-pessoas", "#0d9488", "ajustavel", "bi-people", "Transferências para pessoas", 26, "Despesa" }
                });

            migrationBuilder.Sql("""
                UPDATE transacoes SET categoria_id = 'para-pessoas' WHERE categoria_id IN ('pix-saida', 'ted-saida');
                UPDATE transacoes SET categoria_id = 'de-pessoas' WHERE categoria_id IN ('pix-entrada', 'ted-entrada');
                UPDATE transacoes SET categoria_id = 'ferias-13' WHERE categoria_id IN ('ferias', 'decimo-terceiro');
                UPDATE regras_categoria SET categoria_id = 'para-pessoas' WHERE categoria_id IN ('pix-saida', 'ted-saida');
                UPDATE regras_categoria SET categoria_id = 'de-pessoas' WHERE categoria_id IN ('pix-entrada', 'ted-entrada');
                UPDATE regras_categoria SET categoria_id = 'ferias-13' WHERE categoria_id IN ('ferias', 'decimo-terceiro');
                UPDATE economias_sugeridas SET categoria_id = 'para-pessoas' WHERE categoria_id IN ('pix-saida', 'ted-saida');
                """);

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "decimo-terceiro");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "ferias");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "pix-entrada");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "pix-saida");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "ted-entrada");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "ted-saida");

            migrationBuilder.DeleteData(
                table: "grupos",
                keyColumn: "id",
                keyValue: "transacoes");

            migrationBuilder.DropColumn(
                name: "contraparte",
                table: "transacoes");

            migrationBuilder.DropColumn(
                name: "meio_de_pagamento",
                table: "transacoes");

            migrationBuilder.DropColumn(
                name: "data_contratacao",
                table: "dividas");

            migrationBuilder.DropColumn(
                name: "valor_contratado",
                table: "dividas");

            migrationBuilder.DropColumn(
                name: "versao_dos_dados",
                table: "conexoes");

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "emprestimo-recebido",
                columns: new[] { "nome", "ordem", "tipo" },
                values: new object[] { "Empréstimo recebido", 63, "Transferencia" });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "fgts",
                columns: new[] { "nome", "ordem" },
                values: new object[] { "FGTS", 9 });

        }
    }
}
