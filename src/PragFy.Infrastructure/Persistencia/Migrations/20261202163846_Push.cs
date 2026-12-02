using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PragFy.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Push : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "push_enviado_em",
                table: "notificacoes",
                type: "timestamp with time zone",
                nullable: true);

            // Avisos que já existiam não viram push
            migrationBuilder.Sql("UPDATE notificacoes SET push_enviado_em = criada_em;");

            migrationBuilder.CreateTable(
                name: "dispositivos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<string>(type: "text", nullable: false),
                    token = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    plataforma = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    visto_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dispositivos", x => x.id);
                    table.ForeignKey(
                        name: "fk_dispositivos_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notificacoes_push_enviado_em",
                table: "notificacoes",
                column: "push_enviado_em",
                filter: "push_enviado_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_dispositivos_token",
                table: "dispositivos",
                column: "token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_dispositivos_usuario_id",
                table: "dispositivos",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dispositivos");

            migrationBuilder.DropIndex(
                name: "ix_notificacoes_push_enviado_em",
                table: "notificacoes");

            migrationBuilder.DropColumn(
                name: "push_enviado_em",
                table: "notificacoes");
        }
    }
}
