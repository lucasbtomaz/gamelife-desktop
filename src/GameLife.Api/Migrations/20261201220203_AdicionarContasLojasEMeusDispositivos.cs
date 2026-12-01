using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace gamelife_api.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarContasLojasEMeusDispositivos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContasLojas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    LojaCodigo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Apelido = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContasLojas", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "MeusDispositivos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    DispositivoCodigo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    AdicionadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MeusDispositivos", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ContasLojas_LojaCodigo_Apelido",
                table: "ContasLojas",
                columns: new[] { "LojaCodigo", "Apelido" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MeusDispositivos_DispositivoCodigo",
                table: "MeusDispositivos",
                column: "DispositivoCodigo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContasLojas");

            migrationBuilder.DropTable(
                name: "MeusDispositivos");
        }
    }
}
