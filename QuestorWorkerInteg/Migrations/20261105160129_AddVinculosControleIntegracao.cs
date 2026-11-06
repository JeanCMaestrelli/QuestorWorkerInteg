using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuestorWorkerInteg.Migrations
{
    /// <inheritdoc />
    public partial class AddVinculosControleIntegracao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Item_HashChave",
                table: "APP_Q_Integracao_Item",
                column: "HashChave");

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Item_LoteId_HashChave",
                table: "APP_Q_Integracao_Item",
                columns: new[] { "LoteId", "HashChave" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Lote_CodigoEmpresa_Tipo_Finalizado_CriadoEm",
                table: "APP_Q_Integracao_Lote",
                columns: new[] { "CodigoEmpresa", "Tipo", "Finalizado", "CriadoEm" });

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Integracao_Tentativa_LoteId_Etapa",
                table: "APP_Q_Integracao_Tentativa",
                columns: new[] { "LoteId", "Etapa" },
                unique: true);
            migrationBuilder.AddForeignKey(
                name: "FK_APP_Q_Integracao_Item_APP_Q_Integracao_Lote_LoteId",
                table: "APP_Q_Integracao_Item", column: "LoteId",
                principalTable: "APP_Q_Integracao_Lote", principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(
                name: "FK_APP_Q_Integracao_Tentativa_APP_Q_Integracao_Lote_LoteId",
                table: "APP_Q_Integracao_Tentativa", column: "LoteId",
                principalTable: "APP_Q_Integracao_Lote", principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey("FK_APP_Q_Integracao_Item_APP_Q_Integracao_Lote_LoteId", "APP_Q_Integracao_Item");
            migrationBuilder.DropForeignKey("FK_APP_Q_Integracao_Tentativa_APP_Q_Integracao_Lote_LoteId", "APP_Q_Integracao_Tentativa");
            migrationBuilder.DropIndex("IX_APP_Q_Integracao_Item_HashChave", "APP_Q_Integracao_Item");
            migrationBuilder.DropIndex("IX_APP_Q_Integracao_Item_LoteId_HashChave", "APP_Q_Integracao_Item");
            migrationBuilder.DropIndex("IX_APP_Q_Integracao_Lote_CodigoEmpresa_Tipo_Finalizado_CriadoEm", "APP_Q_Integracao_Lote");
            migrationBuilder.DropIndex("IX_APP_Q_Integracao_Tentativa_LoteId_Etapa", "APP_Q_Integracao_Tentativa");
        }
    }
}
