using gamelife_api.Context;
using gamelife_api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.IO;

namespace GameLife.Desktop;

public static class LocalDatabase
{
    public static string CaminhoPadrao => ObterCaminhoPadrao(AppContext.BaseDirectory);

    public static string CaminhoLegado => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "AppData",
        "Local",
        "GameLife",
        "data",
        "gamelife.db");

    public static string ObterCaminhoPadrao(string baseDirectory)
    {
        ValidarDiretorioPublicado(baseDirectory);
        var applicationDirectory = new DirectoryInfo(Path.GetFullPath(baseDirectory));
        var projectRoot = applicationDirectory.Parent!.Parent!;
        return Path.Combine(projectRoot.FullName, "data", "gamelife.db");
    }

    public static void ValidarDiretorioPublicado(string baseDirectory)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(baseDirectory));
        var isLegacyInstallation = directory.Name.Equals("App", StringComparison.OrdinalIgnoreCase) &&
                                   directory.Parent?.Name.Equals("GameLife", StringComparison.OrdinalIgnoreCase) == true &&
                                   directory.Parent.Parent?.Name.Equals("Local", StringComparison.OrdinalIgnoreCase) == true &&
                                   directory.Parent.Parent.Parent?.Name.Equals("AppData", StringComparison.OrdinalIgnoreCase) == true;
        var isOfficialPublication = directory.Name.Equals("GameLife", StringComparison.OrdinalIgnoreCase) &&
                                    directory.Parent?.Name.Equals("artifacts", StringComparison.OrdinalIgnoreCase) == true &&
                                    directory.Parent.Parent is not null;

        if (isLegacyInstallation)
        {
            throw new InvalidOperationException(
                "Esta instalação antiga do GameLife foi desativada. Use o atalho oficial da Área de Trabalho.");
        }

        if (!isOfficialPublication)
        {
            throw new InvalidOperationException(
                "O GameLife só pode ser executado de 'artifacts\\GameLife'. Use o atalho oficial da Área de Trabalho.");
        }
    }

    public static string ObterConnectionString(string databasePath) =>
        $"Data Source={Path.GetFullPath(databasePath)};Foreign Keys=True;Pooling=False";

    public static string? CriarBackupAntesDeAlterar(string databasePath, string backupDirectory)
    {
        var fullPath = Path.GetFullPath(databasePath);
        if (!File.Exists(fullPath)) return null;

        Directory.CreateDirectory(backupDirectory);
        var backupPath = Path.Combine(
            Path.GetFullPath(backupDirectory),
            $"gamelife-before-change-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.db");

        var sourceBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        var destinationBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = backupPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        };

        using var source = new SqliteConnection(sourceBuilder.ConnectionString);
        using var destination = new SqliteConnection(destinationBuilder.ConnectionString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);

        return backupPath;
    }

    public static async Task PrepararAsync(
        string databasePath,
        string? legacyMySqlConnectionString,
        CancellationToken cancellationToken = default,
        string? legacySqlitePath = null)
    {
        var fullPath = Path.GetFullPath(databasePath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("O diretório do banco local não foi encontrado.");

        Directory.CreateDirectory(directory);
        var databaseAlreadyExisted = File.Exists(fullPath);

        var sqliteOptions = new DbContextOptionsBuilder<GameLifeDbContext>()
            .UseSqlite(ObterConnectionString(fullPath))
            .Options;

        try
        {
            await using var local = new GameLifeDbContext(sqliteOptions);
            await local.Database.EnsureCreatedAsync(cancellationToken);

            var legacyPath = legacySqlitePath;
            var legacyExists = !string.IsNullOrWhiteSpace(legacyPath) && File.Exists(legacyPath);
            var legacyNeedsMerge = legacyExists &&
                                   File.GetLastWriteTimeUtc(legacyPath!) > File.GetLastWriteTimeUtc(fullPath);

            var trackingTableExists = await TabelaExisteAsync(local, "AcompanhamentosJogos", cancellationToken);
            var subscriptionsTableExists = await TabelaExisteAsync(local, "AssinaturasJogos", cancellationToken);
            var compraDigitalExists = await ColunaExisteAsync(local, "PossesJogos", "CompraDigital", cancellationToken);
            var porAssinaturaExists = await ColunaExisteAsync(local, "PossesJogos", "PorAssinatura", cancellationToken);
            var resgatadoExists = await ColunaExisteAsync(local, "PossesJogos", "ResgatadoDeAssinatura", cancellationToken);
            var servicoExigidoExists = await ColunaExisteAsync(local, "PossesJogos", "ServicoExigido", cancellationToken);
            var minhasAssinaturasExists = await TabelaExisteAsync(local, "MinhasAssinaturas", cancellationToken);
            var minhasAssinaturasIndexExists = await IndiceExisteAsync(local, "IX_MinhasAssinaturas_Servico", cancellationToken);
            var alertaSilenciadoExists = await ColunaExisteAsync(local, "ItensListaDesejos", "AlertaBibliotecaSilenciado", cancellationToken);
            var iniciadoEmExists = await ColunaExisteAsync(local, "AcompanhamentosJogos", "IniciadoEm", cancellationToken);
            var avaliacaoExists = await ColunaExisteAsync(local, "AcompanhamentosJogos", "Avaliacao", cancellationToken);
            var contasLojasExists = await TabelaExisteAsync(local, "ContasLojas", cancellationToken) &&
                                    await IndiceExisteAsync(local, "IX_ContasLojas_LojaCodigo_Apelido", cancellationToken);
            var meusDispositivosExists = await TabelaExisteAsync(local, "MeusDispositivos", cancellationToken) &&
                                         await IndiceExisteAsync(local, "IX_MeusDispositivos_DispositivoCodigo", cancellationToken);
            var uniqueOwnershipIndexExists = await IndiceExisteAsync(
                local, "IX_PossesJogos_JogoId_CanalId", cancellationToken);
            var uniqueSubscriptionIndexExists = await IndiceExisteAsync(
                local, "IX_AssinaturasJogos_JogoId_Servico", cancellationToken);
            var steamTablesExist =
                await TabelaExisteAsync(local, "ContasSteam", cancellationToken) &&
                await TabelaExisteAsync(local, "VinculosSteamJogos", cancellationToken) &&
                await TabelaExisteAsync(local, "DadosContasSteamJogos", cancellationToken) &&
                await TabelaExisteAsync(local, "PendenciasVinculoSteam", cancellationToken);

            var schemaNeedsUpgrade = !trackingTableExists ||
                                     !subscriptionsTableExists ||
                                     !compraDigitalExists ||
                                     !porAssinaturaExists ||
                                     !resgatadoExists ||
                                     !servicoExigidoExists ||
                                     !minhasAssinaturasExists ||
                                     !minhasAssinaturasIndexExists ||
                                     !alertaSilenciadoExists ||
                                     !iniciadoEmExists ||
                                     !avaliacaoExists ||
                                     !contasLojasExists ||
                                     !meusDispositivosExists ||
                                     !uniqueOwnershipIndexExists ||
                                     !uniqueSubscriptionIndexExists ||
                                     !steamTablesExist;

            SqliteDatabaseSnapshot? snapshot = null;
            if (databaseAlreadyExisted && (schemaNeedsUpgrade || legacyNeedsMerge))
            {
                var projectRoot = Directory.GetParent(directory)?.FullName ?? directory;
                snapshot = await SqliteDatabaseSafety.CapturarAsync(fullPath, cancellationToken);
                var backupPath = CriarBackupAntesDeAlterar(fullPath, Path.Combine(projectRoot, "Backups"))
                    ?? throw new InvalidOperationException("O backup do banco local não foi criado.");
                var backup = await SqliteDatabaseSafety.CapturarAsync(backupPath, cancellationToken);
                if (!snapshot.Contagens.SequenceEqual(backup.Contagens))
                    throw new InvalidOperationException("As contagens do backup diferem do banco local.");
            }

            if (!uniqueOwnershipIndexExists)
                await ValidarPosseUnicaPorPlataformaAsync(local, cancellationToken);

            await AtualizarEsquemaAsync(
                local,
                compraDigitalExists,
                porAssinaturaExists,
                resgatadoExists,
                servicoExigidoExists,
                alertaSilenciadoExists,
                iniciadoEmExists,
                avaliacaoExists,
                cancellationToken);

            if (legacyNeedsMerge)
            {
                var legacySqliteOptions = new DbContextOptionsBuilder<GameLifeDbContext>()
                    .UseSqlite(ObterConnectionString(legacyPath!))
                    .Options;
                await using var legacySqlite = new GameLifeDbContext(legacySqliteOptions);
                await LegacyDatabaseMigration.MesclarAsync(legacySqlite, local, cancellationToken);
            }

            if (snapshot is not null)
            {
                var atualizado = await SqliteDatabaseSafety.CapturarAsync(fullPath, cancellationToken);
                SqliteDatabaseSafety.ValidarPreservacao(snapshot, atualizado);
            }

            if (!databaseAlreadyExisted &&
                !await local.Jogos.AnyAsync(cancellationToken) &&
                !await local.Canais.AnyAsync(cancellationToken) &&
                !string.IsNullOrWhiteSpace(legacyMySqlConnectionString))
            {
                var legacyOptions = new DbContextOptionsBuilder<GameLifeDbContext>()
                    .UseMySQL(legacyMySqlConnectionString!)
                    .Options;

                await using var legacy = new GameLifeDbContext(legacyOptions);
                await LegacyDatabaseMigration.CopiarAsync(legacy, local, cancellationToken);
            }
        }
        catch
        {
            if (!databaseAlreadyExisted && File.Exists(fullPath))
                File.Delete(fullPath);

            throw;
        }
    }

    private static async Task<bool> TabelaExisteAsync(
        GameLifeDbContext contexto,
        string tableName,
        CancellationToken cancellationToken)
    {
        var connection = contexto.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "$name";
            parameter.Value = tableName;
            command.Parameters.Add(parameter);
            return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) > 0;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task<bool> ColunaExisteAsync(
        GameLifeDbContext contexto,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        var connection = contexto.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            var quotedTable = tableName.Replace("\"", "\"\"");
            command.CommandText = $"PRAGMA table_info(\"{quotedTable}\")";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task<bool> IndiceExisteAsync(
        GameLifeDbContext contexto,
        string indexName,
        CancellationToken cancellationToken)
    {
        var connection = contexto.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = $name";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "$name";
            parameter.Value = indexName;
            command.Parameters.Add(parameter);
            return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken)) > 0;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task ValidarPosseUnicaPorPlataformaAsync(
        GameLifeDbContext contexto,
        CancellationToken cancellationToken)
    {
        var duplicate = await contexto.PossesJogos.AsNoTracking()
            .Select(item => new { item.JogoId, item.CanalId })
            .GroupBy(item => new { item.JogoId, item.CanalId })
            .Where(group => group.Count() > 1)
            .Select(group => new { group.Key.JogoId, group.Key.CanalId })
            .FirstOrDefaultAsync(cancellationToken);

        if (duplicate is not null)
        {
            throw new InvalidOperationException(
                $"O banco contém posses duplicadas para o jogo {duplicate.JogoId} e a plataforma {duplicate.CanalId}. " +
                "O backup foi criado e nenhum registro foi removido.");
        }
    }

    private static async Task AtualizarEsquemaAsync(
        GameLifeDbContext contexto,
        bool compraDigitalExists,
        bool porAssinaturaExists,
        bool resgatadoExists,
        bool servicoExigidoExists,
        bool alertaSilenciadoExists,
        bool iniciadoEmExists,
        bool avaliacaoExists,
        CancellationToken cancellationToken)
    {
        const string criarTabelasEIndices = """
            CREATE TABLE IF NOT EXISTS "AcompanhamentosJogos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AcompanhamentosJogos" PRIMARY KEY AUTOINCREMENT,
                "JogoId" INTEGER NOT NULL,
                "CanalId" INTEGER NOT NULL,
                "PosseJogoId" INTEGER NULL,
                "Status" INTEGER NOT NULL,
                "DataStatus" TEXT NULL,
                "TempoEmHoras" TEXT NULL,
                "ConquistasPossiveis" INTEGER NULL,
                "ConquistasObtidas" INTEGER NULL,
                CONSTRAINT "FK_AcompanhamentosJogos_Jogos_JogoId" FOREIGN KEY ("JogoId") REFERENCES "Jogos" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_AcompanhamentosJogos_Canais_CanalId" FOREIGN KEY ("CanalId") REFERENCES "Canais" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_AcompanhamentosJogos_PossesJogos_PosseJogoId" FOREIGN KEY ("PosseJogoId") REFERENCES "PossesJogos" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX IF NOT EXISTS "IX_AcompanhamentosJogos_CanalId" ON "AcompanhamentosJogos" ("CanalId");
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_AcompanhamentosJogos_JogoId_CanalId" ON "AcompanhamentosJogos" ("JogoId", "CanalId");
            CREATE INDEX IF NOT EXISTS "IX_AcompanhamentosJogos_PosseJogoId" ON "AcompanhamentosJogos" ("PosseJogoId");
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_PossesJogos_JogoId_CanalId" ON "PossesJogos" ("JogoId", "CanalId");
            CREATE TABLE IF NOT EXISTS "MinhasAssinaturas" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_MinhasAssinaturas" PRIMARY KEY AUTOINCREMENT,
                "Servico" TEXT NOT NULL,
                "Ativa" INTEGER NOT NULL,
                "ProximaRenovacao" TEXT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MinhasAssinaturas_Servico" ON "MinhasAssinaturas" ("Servico");
            CREATE TABLE IF NOT EXISTS "AssinaturasJogos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AssinaturasJogos" PRIMARY KEY AUTOINCREMENT,
                "JogoId" INTEGER NOT NULL,
                "Servico" TEXT NOT NULL,
                "Situacao" TEXT NOT NULL,
                "DataDisponibilidade" TEXT NULL,
                "DataEncerramento" TEXT NULL,
                CONSTRAINT "FK_AssinaturasJogos_Jogos_JogoId" FOREIGN KEY ("JogoId") REFERENCES "Jogos" ("Id") ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_AssinaturasJogos_JogoId_Servico" ON "AssinaturasJogos" ("JogoId", "Servico");
            CREATE TABLE IF NOT EXISTS "ContasLojas" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ContasLojas" PRIMARY KEY AUTOINCREMENT,
                "LojaCodigo" TEXT NOT NULL,
                "Apelido" TEXT NOT NULL,
                "CriadaEm" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ContasLojas_LojaCodigo_Apelido" ON "ContasLojas" ("LojaCodigo", "Apelido");
            CREATE TABLE IF NOT EXISTS "MeusDispositivos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_MeusDispositivos" PRIMARY KEY AUTOINCREMENT,
                "DispositivoCodigo" TEXT NOT NULL,
                "AdicionadoEm" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MeusDispositivos_DispositivoCodigo" ON "MeusDispositivos" ("DispositivoCodigo");
            CREATE TABLE IF NOT EXISTS "ContasSteam" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_ContasSteam" PRIMARY KEY AUTOINCREMENT,
                "SteamId" TEXT NOT NULL,
                "Apelido" TEXT NOT NULL,
                "UltimaSincronizacao" TEXT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ContasSteam_SteamId" ON "ContasSteam" ("SteamId");
            CREATE TABLE IF NOT EXISTS "DadosContasSteamJogos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_DadosContasSteamJogos" PRIMARY KEY AUTOINCREMENT,
                "ContaSteamId" INTEGER NOT NULL,
                "AppId" INTEGER NOT NULL,
                "NomeSteam" TEXT NULL,
                "MinutosJogados" INTEGER NOT NULL,
                "UltimaVezJogado" TEXT NULL,
                "ConquistasLidasEm" TEXT NULL,
                "ConquistasObtidas" INTEGER NULL,
                "ConquistasPossiveis" INTEGER NULL,
                "CemPorCentoEm" TEXT NULL,
                "AtualizadoEm" TEXT NOT NULL,
                CONSTRAINT "FK_DadosContasSteamJogos_ContasSteam_ContaSteamId" FOREIGN KEY ("ContaSteamId") REFERENCES "ContasSteam" ("Id") ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_DadosContasSteamJogos_ContaSteamId_AppId" ON "DadosContasSteamJogos" ("ContaSteamId", "AppId");
            CREATE TABLE IF NOT EXISTS "PendenciasVinculoSteam" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_PendenciasVinculoSteam" PRIMARY KEY AUTOINCREMENT,
                "AppId" INTEGER NOT NULL,
                "NomeSteam" TEXT NOT NULL,
                "Origem" INTEGER NOT NULL,
                "JogoSugeridoId" INTEGER NULL,
                "Situacao" INTEGER NOT NULL,
                "CriadaEm" TEXT NOT NULL,
                CONSTRAINT "FK_PendenciasVinculoSteam_Jogos_JogoSugeridoId" FOREIGN KEY ("JogoSugeridoId") REFERENCES "Jogos" ("Id") ON DELETE SET NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_PendenciasVinculoSteam_AppId_Origem" ON "PendenciasVinculoSteam" ("AppId", "Origem");
            CREATE INDEX IF NOT EXISTS "IX_PendenciasVinculoSteam_JogoSugeridoId" ON "PendenciasVinculoSteam" ("JogoSugeridoId");
            CREATE TABLE IF NOT EXISTS "VinculosSteamJogos" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_VinculosSteamJogos" PRIMARY KEY AUTOINCREMENT,
                "AppId" INTEGER NOT NULL,
                "JogoId" INTEGER NOT NULL,
                CONSTRAINT "FK_VinculosSteamJogos_Jogos_JogoId" FOREIGN KEY ("JogoId") REFERENCES "Jogos" ("Id") ON DELETE CASCADE
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_VinculosSteamJogos_AppId" ON "VinculosSteamJogos" ("AppId");
            CREATE INDEX IF NOT EXISTS "IX_VinculosSteamJogos_JogoId" ON "VinculosSteamJogos" ("JogoId");
            """;

        await using var transaction = await contexto.Database.BeginTransactionAsync(cancellationToken);
        await contexto.Database.ExecuteSqlRawAsync(criarTabelasEIndices, cancellationToken);

        if (!compraDigitalExists)
        {
            await contexto.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE "PossesJogos" ADD COLUMN "CompraDigital" INTEGER NOT NULL DEFAULT 0;
                UPDATE "PossesJogos" SET "CompraDigital" = 1 WHERE "MidiaFisica" = 0;
                """,
                cancellationToken);
        }

        if (!porAssinaturaExists)
        {
            await contexto.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "PossesJogos" ADD COLUMN "PorAssinatura" INTEGER NOT NULL DEFAULT 0;""",
                cancellationToken);
        }

        if (!resgatadoExists)
            await contexto.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "PossesJogos" ADD COLUMN "ResgatadoDeAssinatura" INTEGER NOT NULL DEFAULT 0;""",
                cancellationToken);

        if (!servicoExigidoExists)
            await contexto.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "PossesJogos" ADD COLUMN "ServicoExigido" TEXT NULL;""",
                cancellationToken);

        if (!alertaSilenciadoExists)
        {
            await contexto.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "ItensListaDesejos" ADD COLUMN "AlertaBibliotecaSilenciado" INTEGER NOT NULL DEFAULT 0;""",
                cancellationToken);
        }

        // Colunas opcionais e nulas: registros existentes continuam válidos sem nenhuma reescrita.
        if (!iniciadoEmExists)
            await contexto.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "AcompanhamentosJogos" ADD COLUMN "IniciadoEm" TEXT NULL;""",
                cancellationToken);

        if (!avaliacaoExists)
            await contexto.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "AcompanhamentosJogos" ADD COLUMN "Avaliacao" INTEGER NULL;""",
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }
}
