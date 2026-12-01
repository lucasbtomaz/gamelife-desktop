using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace gamelife_api.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarIntegracaoSteam : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContasSteam",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    SteamId = table.Column<string>(type: "varchar(17)", maxLength: 17, nullable: false),
                    Apelido = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    UltimaSincronizacao = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContasSteam", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PendenciasVinculoSteam",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    AppId = table.Column<int>(type: "int", nullable: false),
                    NomeSteam = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Origem = table.Column<int>(type: "int", nullable: false),
                    JogoSugeridoId = table.Column<int>(type: "int", nullable: true),
                    Situacao = table.Column<int>(type: "int", nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PendenciasVinculoSteam", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PendenciasVinculoSteam_Jogos_JogoSugeridoId",
                        column: x => x.JogoSugeridoId,
                        principalTable: "Jogos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "VinculosSteamJogos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    AppId = table.Column<int>(type: "int", nullable: false),
                    JogoId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VinculosSteamJogos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VinculosSteamJogos_Jogos_JogoId",
                        column: x => x.JogoId,
                        principalTable: "Jogos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DadosContasSteamJogos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ContaSteamId = table.Column<int>(type: "int", nullable: false),
                    AppId = table.Column<int>(type: "int", nullable: false),
                    NomeSteam = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    MinutosJogados = table.Column<int>(type: "int", nullable: false),
                    UltimaVezJogado = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ConquistasLidasEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ConquistasObtidas = table.Column<int>(type: "int", nullable: true),
                    ConquistasPossiveis = table.Column<int>(type: "int", nullable: true),
                    CemPorCentoEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DadosContasSteamJogos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DadosContasSteamJogos_ContasSteam_ContaSteamId",
                        column: x => x.ContaSteamId,
                        principalTable: "ContasSteam",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ContasSteam_SteamId",
                table: "ContasSteam",
                column: "SteamId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DadosContasSteamJogos_ContaSteamId_AppId",
                table: "DadosContasSteamJogos",
                columns: new[] { "ContaSteamId", "AppId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendenciasVinculoSteam_AppId_Origem",
                table: "PendenciasVinculoSteam",
                columns: new[] { "AppId", "Origem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PendenciasVinculoSteam_JogoSugeridoId",
                table: "PendenciasVinculoSteam",
                column: "JogoSugeridoId");

            migrationBuilder.CreateIndex(
                name: "IX_VinculosSteamJogos_AppId",
                table: "VinculosSteamJogos",
                column: "AppId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VinculosSteamJogos_JogoId",
                table: "VinculosSteamJogos",
                column: "JogoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DadosContasSteamJogos");

            migrationBuilder.DropTable(
                name: "PendenciasVinculoSteam");

            migrationBuilder.DropTable(
                name: "VinculosSteamJogos");

            migrationBuilder.DropTable(
                name: "ContasSteam");
        }
    }
}
