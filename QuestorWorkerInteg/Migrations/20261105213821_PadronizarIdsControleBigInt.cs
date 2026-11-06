using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuestorWorkerInteg.Migrations;

public partial class PadronizarIdsControleBigInt : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Executar em manutenção, sem Worker ativo. Não converter GUID em número por cast.
        // A coluna antiga permanece como IdLegado para histórico e contingências anteriores.
        foreach (var tabela in new[] { "Lote", "Item", "Tentativa" })
        {
            migrationBuilder.Sql($"""
                ALTER TABLE `APP_Q_Integracao_{tabela}`
                    ADD COLUMN `IdNumerico` bigint NOT NULL AUTO_INCREMENT,
                    ADD UNIQUE INDEX `UX_Migracao_{tabela}_IdNumerico` (`IdNumerico`);
                """);
        }

        foreach (var tabela in new[] { "Item", "Tentativa" })
        {
            migrationBuilder.Sql($"""
                ALTER TABLE `APP_Q_Integracao_{tabela}` ADD COLUMN `LoteIdNumerico` bigint NULL;
                UPDATE `APP_Q_Integracao_{tabela}` AS filho
                INNER JOIN `APP_Q_Integracao_Lote` AS lote ON lote.`Id` = filho.`LoteId`
                SET filho.`LoteIdNumerico` = lote.`IdNumerico`;
                """);
            migrationBuilder.DropForeignKey(
                $"FK_APP_Q_Integracao_{tabela}_APP_Q_Integracao_Lote_LoteId", $"APP_Q_Integracao_{tabela}");
        }

        migrationBuilder.Sql("""
            ALTER TABLE `APP_Q_Integracao_Lote`
                DROP PRIMARY KEY,
                CHANGE COLUMN `Id` `IdLegado` varchar(32) NULL,
                CHANGE COLUMN `IdNumerico` `Id` bigint NOT NULL AUTO_INCREMENT,
                ADD PRIMARY KEY (`Id`),
                DROP INDEX `UX_Migracao_Lote_IdNumerico`,
                ADD UNIQUE INDEX `IX_APP_Q_Integracao_Lote_IdLegado` (`IdLegado`);
            """);

        foreach (var tabela in new[] { "Item", "Tentativa" })
        {
            var colunaUnica = tabela == "Item" ? "HashChave" : "Etapa";
            migrationBuilder.Sql($"""
                ALTER TABLE `APP_Q_Integracao_{tabela}`
                    DROP INDEX `IX_APP_Q_Integracao_{tabela}_LoteId_{colunaUnica}`,
                    DROP PRIMARY KEY,
                    CHANGE COLUMN `Id` `IdLegado` varchar(32) NULL,
                    CHANGE COLUMN `IdNumerico` `Id` bigint NOT NULL AUTO_INCREMENT,
                    DROP COLUMN `LoteId`,
                    CHANGE COLUMN `LoteIdNumerico` `LoteId` bigint NOT NULL,
                    ADD PRIMARY KEY (`Id`),
                    DROP INDEX `UX_Migracao_{tabela}_IdNumerico`,
                    ADD UNIQUE INDEX `IX_APP_Q_Integracao_{tabela}_IdLegado` (`IdLegado`),
                    ADD UNIQUE INDEX `IX_APP_Q_Integracao_{tabela}_LoteId_{colunaUnica}` (`LoteId`, `{colunaUnica}`);
                """);
            migrationBuilder.AddForeignKey(
                $"FK_APP_Q_Integracao_{tabela}_APP_Q_Integracao_Lote_LoteId",
                $"APP_Q_Integracao_{tabela}", "LoteId", "APP_Q_Integracao_Lote", principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException(
            "O retorno para IDs GUID exige uma migração específica usando IdLegado e os vínculos atuais. Downgrade automático bloqueado para preservar o histórico.");
}
