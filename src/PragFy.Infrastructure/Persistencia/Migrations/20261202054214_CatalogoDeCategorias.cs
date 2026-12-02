using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CatalogoDeCategorias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "grupos",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    descricao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grupos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "categorias",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    grupo_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    cor = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    icone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categorias", x => x.id);
                    table.ForeignKey(
                        name: "fk_categorias_grupos_grupo_id",
                        column: x => x.grupo_id,
                        principalTable: "grupos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "beneficios", "#16a34a", null, "bi-bank2", "Benefícios do governo", 4, "Receita" },
                    { "bicos", "#8b5cf6", null, "bi-stars", "Bicos e extras", 2, "Receita" },
                    { "outrasrec", "#64748b", null, "bi-plus-circle", "Outras entradas", 6, "Receita" },
                    { "rendimentos", "#3355ff", null, "bi-graph-up", "Rendimentos", 5, "Receita" },
                    { "salario", "#1a9e5c", null, "bi-briefcase", "Salário", 1, "Receita" },
                    { "vendas", "#0891b2", null, "bi-basket", "Vendas", 3, "Receita" }
                });

            migrationBuilder.InsertData(
                table: "grupos",
                columns: new[] { "id", "cor", "descricao", "nome", "ordem" },
                values: new object[,]
                {
                    { "ajustavel", "#f59e0b", "Onde costuma estar a economia.", "Dá para ajustar", 2 },
                    { "custo-dinheiro", "#e05252", "Juros e tarifas: dinheiro que não volta.", "Custo do dinheiro", 3 },
                    { "divida", "#8b5cf6", "Parcelas e pagamentos de dívidas.", "Pagamento de dívidas", 5 },
                    { "essencial", "#3355ff", "Não cortamos o essencial.", "Essencial", 1 },
                    { "risco", "#db2777", "Gastos que podem virar um problema.", "Risco", 4 }
                });

            migrationBuilder.InsertData(
                table: "categorias",
                columns: new[] { "id", "cor", "grupo_id", "icone", "nome", "ordem", "tipo" },
                values: new object[,]
                {
                    { "apostas", "#be185d", "risco", "bi-dice-5", "Apostas", 40, "Despesa" },
                    { "apps", "#38bdf8", "ajustavel", "bi-car-front", "Apps de transporte", 21, "Despesa" },
                    { "assinaturas", "#a78bfa", "ajustavel", "bi-play-btn", "Assinaturas", 22, "Despesa" },
                    { "celular", "#0ea5e9", "essencial", "bi-phone", "Celular e internet", 15, "Despesa" },
                    { "contas", "#6366f1", "essencial", "bi-lightning", "Contas da casa", 11, "Despesa" },
                    { "delivery", "#fb923c", "ajustavel", "bi-bag", "Delivery e lanches", 20, "Despesa" },
                    { "educacao", "#14b8a6", "essencial", "bi-mortarboard", "Educação", 16, "Despesa" },
                    { "juros", "#ef4444", "custo-dinheiro", "bi-percent", "Juros e encargos", 30, "Despesa" },
                    { "lazer", "#65a30d", "ajustavel", "bi-controller", "Lazer", 23, "Despesa" },
                    { "mercado", "#f59e0b", "essencial", "bi-cart", "Mercado", 12, "Despesa" },
                    { "moradia", "#e55353", "essencial", "bi-house", "Moradia", 10, "Despesa" },
                    { "outros", "#94a3b8", "ajustavel", "bi-three-dots", "Outros gastos", 25, "Despesa" },
                    { "parcelas", "#7c3aed", "divida", "bi-credit-card", "Parcelas de dívidas", 50, "Despesa" },
                    { "saude", "#db2777", "essencial", "bi-heart-pulse", "Saúde", 14, "Despesa" },
                    { "tarifas", "#f87171", "custo-dinheiro", "bi-bank", "Tarifas bancárias", 31, "Despesa" },
                    { "transporte", "#0891b2", "essencial", "bi-bus-front", "Transporte", 13, "Despesa" },
                    { "vestuario", "#c084fc", "ajustavel", "bi-bag-heart", "Vestuário", 24, "Despesa" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_categorias_grupo_id",
                table: "categorias",
                column: "grupo_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "categorias");

            migrationBuilder.DropTable(
                name: "grupos");
        }
    }
}
