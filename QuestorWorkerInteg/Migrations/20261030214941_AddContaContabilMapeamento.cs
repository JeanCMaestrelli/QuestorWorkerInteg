using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuestorWorkerInteg.Migrations
{
    /// <inheritdoc />
    public partial class AddContaContabilMapeamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A tentativa anterior criou a tabela antes de falhar ao criar o índice.
            // IF NOT EXISTS permite retomar a migration sem recriar essa tabela.
            migrationBuilder.Sql("CREATE TABLE IF NOT EXISTS `APP_Q_Conta_Contabil_Mapeamento` (`Id` int NOT NULL AUTO_INCREMENT, `CdContCtblTeknisa` varchar(14) COLLATE utf8mb4_unicode_ci NOT NULL, `ContactbQuestor` varchar(20) COLLATE utf8mb4_unicode_ci NOT NULL, PRIMARY KEY (`Id`)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;");

            migrationBuilder.CreateIndex(
                name: "IX_APP_Q_Conta_Contabil_Mapeamento_CdContCtblTeknisa",
                table: "APP_Q_Conta_Contabil_Mapeamento",
                column: "CdContCtblTeknisa",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "APP_Q_Conta_Contabil_Mapeamento");
        }
    }
}
