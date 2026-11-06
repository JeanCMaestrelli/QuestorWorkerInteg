using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuestorWorkerInteg.Migrations
{
    /// <inheritdoc />
    public partial class SimplificarControlePorLote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Limpeza autorizada dos dados de teste, restrita às três tabelas de controle.
            // DELETE preserva os contadores AUTO_INCREMENT; não reutilizar IDs de contingências antigas.
            migrationBuilder.Sql("""
                DELETE FROM `APP_Q_Integracao_Tentativa`;
                DELETE FROM `APP_Q_Integracao_Item`;
                DELETE FROM `APP_Q_Integracao_Lote`;
                """);
            migrationBuilder.DropIndex(
                name: "IX_APP_Q_Integracao_Tentativa_IdLegado",
                table: "APP_Q_Integracao_Tentativa");

            migrationBuilder.DropIndex(
                name: "IX_APP_Q_Integracao_Lote_IdLegado",
                table: "APP_Q_Integracao_Lote");

            migrationBuilder.DropIndex(
                name: "IX_APP_Q_Integracao_Item_IdLegado",
                table: "APP_Q_Integracao_Item");

            migrationBuilder.DropColumn(
                name: "IdLegado",
                table: "APP_Q_Integracao_Tentativa");

            migrationBuilder.DropColumn(
                name: "ContextoJson",
                table: "APP_Q_Integracao_Lote");

            migrationBuilder.DropColumn(
                name: "IdLegado",
                table: "APP_Q_Integracao_Lote");

            migrationBuilder.DropColumn(
                name: "IdLegado",
                table: "APP_Q_Integracao_Item");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdLegado",
                table: "APP_Q_Integracao_Tentativa",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true,
                collation: "utf8mb4_unicode_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ContextoJson",
                table: "APP_Q_Integracao_Lote",
                type: "longtext",
                nullable: false,
                defaultValue: "",
                collation: "utf8mb4_unicode_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "IdLegado",
                table: "APP_Q_Integracao_Lote",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true,
                collation: "utf8mb4_unicode_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "IdLegado",
                table: "APP_Q_Integracao_Item",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true,
                collation: "utf8mb4_unicode_ci")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Tentativa_IdLegado",
                table: "APP_Q_Integracao_Tentativa",
                column: "IdLegado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Lote_IdLegado",
                table: "APP_Q_Integracao_Lote",
                column: "IdLegado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Item_IdLegado",
                table: "APP_Q_Integracao_Item",
                column: "IdLegado",
                unique: true);
        }
    }
}
