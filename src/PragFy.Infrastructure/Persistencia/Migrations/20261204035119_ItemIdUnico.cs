using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ItemIdUnico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_conexoes_usuario_id_item_id",
                table: "conexoes");

            migrationBuilder.CreateIndex(
                name: "ix_conexoes_item_id",
                table: "conexoes",
                column: "item_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conexoes_usuario_id",
                table: "conexoes",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_conexoes_item_id",
                table: "conexoes");

            migrationBuilder.DropIndex(
                name: "ix_conexoes_usuario_id",
                table: "conexoes");

            migrationBuilder.CreateIndex(
                name: "ix_conexoes_usuario_id_item_id",
                table: "conexoes",
                columns: new[] { "usuario_id", "item_id" },
                unique: true);
        }
    }
}
