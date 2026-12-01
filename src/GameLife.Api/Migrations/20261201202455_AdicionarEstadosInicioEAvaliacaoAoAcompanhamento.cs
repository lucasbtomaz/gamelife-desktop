using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace gamelife_api.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarEstadosInicioEAvaliacaoAoAcompanhamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Avaliacao",
                table: "AcompanhamentosJogos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "IniciadoEm",
                table: "AcompanhamentosJogos",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Avaliacao",
                table: "AcompanhamentosJogos");

            migrationBuilder.DropColumn(
                name: "IniciadoEm",
                table: "AcompanhamentosJogos");
        }
    }
}
