using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuestorWorkerInteg.Migrations
{
    /// <inheritdoc />
    public partial class BaselineApiTeknisa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Baseline do schema existente: não recria objetos do banco.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intencionalmente vazio: reverter o baseline não deve apagar tabelas existentes.
        }
    }
}
