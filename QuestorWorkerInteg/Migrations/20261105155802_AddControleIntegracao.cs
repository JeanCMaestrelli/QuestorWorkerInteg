using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuestorWorkerInteg.Migrations
{
    /// <inheritdoc />
    public partial class AddControleIntegracao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tabelas podem existir de uma tentativa interrompida por permissões.
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS `APP_Q_Integracao_Lote` (
                    `Id` varchar(32) NOT NULL,
                    `Tipo` varchar(20) NOT NULL,
                    `CodigoEmpresa` varchar(20) NOT NULL,
                    `Status` varchar(40) NOT NULL,
                    `Finalizado` tinyint(1) NOT NULL,
                    `CriadoEm` datetime(6) NOT NULL,
                    `FinalizadoEm` datetime(6) NULL,
                    `Lancamentos` int NOT NULL,
                    `Rateios` int NOT NULL,
                    `Inconsistencias` int NOT NULL,
                    `Integrados` int NOT NULL,
                    `Recusados` int NOT NULL,
                    `ContextoJson` longtext NOT NULL,
                    `ValidacaoJson` longtext NOT NULL,
                    `Erro` longtext NULL,
                    PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """);

            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS `APP_Q_Integracao_Item` (
                    `Id` varchar(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `LoteId` varchar(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `HashChave` varchar(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `NumeroLinha` int NOT NULL,
                    `CdFilial` varchar(20) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                    `NrLancCont` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                    `IdQuestor` varchar(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                    `Status` varchar(40) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `Erro` longtext CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                    `OrigemJson` longtext CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    CONSTRAINT `PK_APP_Q_Integracao_Item` PRIMARY KEY (`Id`)
                ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """);

            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS `APP_Q_Integracao_Tentativa` (
                    `Id` varchar(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `LoteId` varchar(32) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `Etapa` varchar(30) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `Status` varchar(40) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `Requisicao` longtext CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                    `Resposta` longtext CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                    `HttpStatusCode` int NULL,
                    `SessaoExpirada` tinyint(1) NOT NULL,
                    `CriadoEm` datetime(6) NOT NULL,
                    `EnviadoEm` datetime(6) NULL,
                    `RespondidoEm` datetime(6) NULL,
                    `Erro` longtext CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NULL,
                    CONSTRAINT `PK_APP_Q_Integracao_Tentativa` PRIMARY KEY (`Id`)
                ) CHARACTER SET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "APP_Q_Integracao_Item");

            migrationBuilder.DropTable(
                name: "APP_Q_Integracao_Tentativa");

            migrationBuilder.DropTable(
                name: "APP_Q_Integracao_Lote");
        }
    }
}
