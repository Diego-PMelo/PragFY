using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ServicosOnline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // O grupo vem antes: apps e assinaturas passam a apontar para ele
            migrationBuilder.InsertData(
                table: "grupos",
                columns: new[] { "id", "cor", "descricao", "nome", "ordem" },
                values: new object[] { "servicos", "#0891b2", "Apps e serviços online: delivery, transporte, streaming, compras.", "Serviços", 7 });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "apps",
                columns: new[] { "grupo_id", "nome", "ordem" },
                values: new object[] { "servicos", "Transporte por app", 42 });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "assinaturas",
                columns: new[] { "grupo_id", "icone", "nome", "ordem" },
                values: new object[] { "servicos", "bi-grid", "Apps e jogos", 44 });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "delivery",
                columns: new[] { "icone", "nome" },
                values: new object[] { "bi-cup-hot", "Restaurantes e lanches" });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "compras-online", "#eab308", "servicos", "bi-box-seam", "Compras online", 45, "Despesa" },
                    { "delivery-app", "#f97316", "servicos", "bi-bicycle", "Delivery", 41, "Despesa" },
                    { "streaming", "#e11d48", "servicos", "bi-tv", "Streaming", 43, "Despesa" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // As categorias novas voltam para as antigas antes de sumir
            migrationBuilder.Sql("""
                UPDATE transacoes SET categoria_id = CASE categoria_id
                    WHEN 'delivery-app' THEN 'delivery' WHEN 'streaming' THEN 'assinaturas' ELSE 'outros' END
                WHERE categoria_id IN ('delivery-app', 'streaming', 'compras-online');
                UPDATE transacoes SET sugestao_categoria_id = NULL, sugestao_porque = NULL
                WHERE sugestao_categoria_id IN ('delivery-app', 'streaming', 'compras-online');
                UPDATE regras_categoria SET categoria_id = CASE categoria_id
                    WHEN 'delivery-app' THEN 'delivery' WHEN 'streaming' THEN 'assinaturas' ELSE 'outros' END
                WHERE categoria_id IN ('delivery-app', 'streaming', 'compras-online');
                UPDATE economias_sugeridas SET categoria_id = CASE categoria_id
                    WHEN 'delivery-app' THEN 'delivery' WHEN 'streaming' THEN 'assinaturas' ELSE 'outros' END
                WHERE categoria_id IN ('delivery-app', 'streaming', 'compras-online');
                """);

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "apps",
                columns: new[] { "grupo_id", "nome", "ordem" },
                values: new object[] { "ajustavel", "Apps de transporte", 21 });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "assinaturas",
                columns: new[] { "grupo_id", "icone", "nome", "ordem" },
                values: new object[] { "ajustavel", "bi-play-btn", "Assinaturas", 22 });

            migrationBuilder.UpdateData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "delivery",
                columns: new[] { "icone", "nome" },
                values: new object[] { "bi-bag", "Delivery e lanches" });

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "compras-online");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "delivery-app");

            migrationBuilder.DeleteData(
                table: "categorias",
                keyColumn: "id",
                keyValue: "streaming");

            migrationBuilder.DeleteData(
                table: "grupos",
                keyColumn: "id",
                keyValue: "servicos");
        }
    }
}
