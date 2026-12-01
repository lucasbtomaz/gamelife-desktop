using gamelife_api.Contracts;
using gamelife_api.Importacao.Zerados;
using gamelife_api.Models;
using gamelife_api.Models.Steam;
using gamelife_api.Tests.Steam;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Tests.Importacao;

/// <summary>Relógio fixo para que "data no futuro" não dependa do dia em que o teste roda.</summary>
public sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => agora;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

/// <summary>
/// Importação de zerados contra um SQLite em memória isolado:
/// nada aqui toca em data/gamelife.db, na Área de Trabalho ou no AppData.
/// </summary>
public sealed class ImportacaoZeradosServiceTests : IDisposable
{
    private const string Cabecalho = "Jogo;Plataforma;Zerado em;Horas;Conquistas;Total de conquistas;AppID";

    private readonly BancoSqliteEmMemoria _banco = new();
    private readonly TravaImportacaoZerados _trava = new();
    private readonly RelogioFixo _relogio = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    public void Dispose() => _banco.Dispose();

    private static string Csv(params string[] linhas) => string.Join("\r\n", [Cabecalho, .. linhas]) + "\r\n";

    private async Task<AnaliseImportacaoZeradosResponse> AnalisarAsync(string csv, MapeamentoZeradosRequest? mapeamento = null)
    {
        await using var contexto = _banco.NovoContexto();
        return await new ImportacaoZeradosService(contexto, _trava, _relogio)
            .AnalisarAsync(new AnalisarImportacaoZeradosRequest(csv, mapeamento), CancellationToken.None);
    }

    private async Task<ResultadoImportacaoZeradosResponse> ImportarAsync(
        string csv, AnaliseImportacaoZeradosResponse analise, params DecisaoLinhaZeradoRequest[] decisoes)
    {
        await using var contexto = _banco.NovoContexto();
        return await new ImportacaoZeradosService(contexto, _trava, _relogio).ImportarAsync(
            new ImportarZeradosRequest(csv, analise.Mapeamento, analise.Assinatura, decisoes), CancellationToken.None);
    }

    /// <summary>Importa aceitando as sugestões da prévia, como faz a tela quando nada é alterado.</summary>
    private async Task<ResultadoImportacaoZeradosResponse> ImportarComSugestoesAsync(string csv, params DecisaoLinhaZeradoRequest[] extras)
    {
        var analise = await AnalisarAsync(csv);
        var decisoes = analise.Linhas
            .Where(linha => linha.AcaoSugerida is not null && extras.All(extra => extra.Linha != linha.Linha))
            .Select(linha => new DecisaoLinhaZeradoRequest(linha.Linha, linha.AcaoSugerida!, linha.JogoSugeridoId, false))
            .Concat(extras)
            .ToArray();
        return await ImportarAsync(csv, analise, decisoes);
    }

    private async Task<int> CriarJogoAsync(string titulo, string? plataforma = null, Action<AcompanhamentoJogo>? acompanhamento = null)
    {
        await using var contexto = _banco.NovoContexto();
        var jogo = new Jogo { Titulo = titulo };
        contexto.Jogos.Add(jogo);
        if (plataforma is not null)
        {
            var canal = await contexto.Canais.FirstOrDefaultAsync(item => item.Nome == plataforma)
                        ?? new Canal { Nome = plataforma, PermitePosse = true };
            var posse = new PosseJogo { Jogo = jogo, Canal = canal, CompraDigital = true };
            contexto.PossesJogos.Add(posse);
            if (acompanhamento is not null)
            {
                var registro = new AcompanhamentoJogo { Jogo = jogo, Canal = canal, PosseJogo = posse };
                acompanhamento(registro);
                contexto.AcompanhamentosJogos.Add(registro);
            }
        }

        await contexto.SaveChangesAsync();
        return jogo.Id;
    }

    private async Task<(int Jogos, int Canais, int Acompanhamentos, int Posses, int Vinculos)> ContarAsync()
    {
        await using var contexto = _banco.NovoContexto();
        return (await contexto.Jogos.CountAsync(), await contexto.Canais.CountAsync(),
            await contexto.AcompanhamentosJogos.CountAsync(), await contexto.PossesJogos.CountAsync(),
            await contexto.VinculosSteamJogos.CountAsync());
    }

    [Fact]
    public async Task ColunasSaoSugeridasPeloCabecalho()
    {
        var analise = await AnalisarAsync(Csv("Hades;PC;10/02/2021;;;;"));

        Assert.Equal(new MapeamentoZeradosRequest(0, 1, 2, null, 3, 4, 5, 6), analise.Mapeamento);
        Assert.Empty(analise.ErrosArquivo);
    }

    [Fact]
    public async Task JogosNovosViramZeradosSemCriarPosseNaBiblioteca()
    {
        var csv = Csv("Hades;PC;10/02/2021;45,5;40;49;", "Celeste;Switch;2019;;;;");

        var analise = await AnalisarAsync(csv);
        Assert.Equal(2, analise.Contagem.Novos);
        var resultado = await ImportarComSugestoesAsync(csv);

        Assert.Equal(2, resultado.Importados);
        Assert.Equal(2, resultado.PlataformasCriadas);
        await using var contexto = _banco.NovoContexto();
        var hades = await contexto.AcompanhamentosJogos.Include(item => item.Jogo).Include(item => item.Canal)
            .SingleAsync(item => item.Jogo.Titulo == "Hades");
        Assert.Equal(StatusAcompanhamentoJogo.Zerado, hades.Status);
        Assert.Equal(new DateTime(2021, 2, 10), hades.DataStatus);
        Assert.Equal(45.5m, hades.TempoEmHoras);
        Assert.Equal(40, hades.ConquistasObtidas);
        Assert.Equal(49, hades.ConquistasPossiveis);
        Assert.Null(hades.PosseJogoId);
        Assert.Equal("PC", hades.Canal.Nome);
        var celeste = await contexto.AcompanhamentosJogos.SingleAsync(item => item.Jogo.Titulo == "Celeste");
        Assert.Equal(new DateTime(2019, 1, 1), celeste.DataStatus);
        Assert.Null(celeste.TempoEmHoras);
        Assert.Equal(0, await contexto.PossesJogos.CountAsync());
    }

    [Fact]
    public async Task MesmoJogoEmPlataformasDiferentesViraUmaFicha()
    {
        var resultado = await ImportarComSugestoesAsync(Csv("Hollow Knight;PC;2018;;;;", "Hollow Knight;Switch;2022;;;;"));

        Assert.Equal(2, resultado.Importados);
        Assert.Equal(1, resultado.FichasCriadas);
        var contagem = await ContarAsync();
        Assert.Equal(1, contagem.Jogos);
        Assert.Equal(2, contagem.Acompanhamentos);
    }

    [Fact]
    public async Task LinhasRepetidasNoArquivoSaoIgnoradas()
    {
        var csv = Csv(
            "Dark Souls III;Steam;2020;;;;374320",
            "DARK SOULS™ III;steam;2021;;;;",
            "Outro nome;Steam;2020;;;;374320",
            "Dark Souls III;PS4;2017;;;;");

        var analise = await AnalisarAsync(csv);

        Assert.Equal(2, analise.Contagem.Repetidos);
        var repetida = analise.Linhas.Single(linha => linha.Linha == 3);
        Assert.Equal("Repetido", repetida.Situacao);
        Assert.Equal(2, repetida.RepetidaDaLinha);
        Assert.Contains(repetida.Avisos, aviso => aviso.Contains("diferem"));
        Assert.Equal(2, analise.Linhas.Single(linha => linha.Linha == 4).RepetidaDaLinha);
        Assert.Equal("Novo", analise.Linhas.Single(linha => linha.Linha == 5).Situacao);

        var resultado = await ImportarComSugestoesAsync(csv);
        Assert.Equal(2, resultado.Importados);
        Assert.Equal(2, resultado.Ignorados);
        Assert.Equal(1, (await ContarAsync()).Jogos);
    }

    [Fact]
    public async Task TituloParecidoNaoEhUnidoAutomaticamente()
    {
        await CriarJogoAsync("Dark Souls III", "Steam");
        var csv = Csv("DARK SOULS III: Deluxe Edition;Steam;2020;;;;");

        var analise = await AnalisarAsync(csv);

        var linha = analise.Linhas.Single();
        Assert.Equal("Correspondencia", linha.Situacao);
        Assert.True(linha.Ambigua);
        Assert.Null(linha.AcaoSugerida);
        Assert.Equal("TituloParecido", linha.Candidatos.Single().Motivo);

        var erro = await Assert.ThrowsAsync<ImportacaoZeradosException>(() => ImportarAsync(csv, analise));
        Assert.Contains("Decida", erro.Message);
        Assert.Equal(0, (await ContarAsync()).Acompanhamentos);
    }

    [Fact]
    public async Task VariasFichasComOMesmoTituloSaoAmbiguas()
    {
        var primeira = await CriarJogoAsync("Resident Evil 4", "PS2");
        var segunda = await CriarJogoAsync("Resident Evil 4", "PS5");
        var csv = Csv("Resident Evil 4;PS5;2023;;;;");

        var analise = await AnalisarAsync(csv);

        var linha = analise.Linhas.Single();
        Assert.True(linha.Ambigua);
        Assert.Null(linha.JogoSugeridoId);
        Assert.Equal([primeira, segunda], linha.Candidatos.Select(item => item.JogoId));
        Assert.Equal(["PS2"], linha.Candidatos[0].Plataformas);

        var resultado = await ImportarAsync(csv, analise, new DecisaoLinhaZeradoRequest(2, "Unir", segunda, false));
        Assert.Equal(1, resultado.Unidos);
        await using var contexto = _banco.NovoContexto();
        var acompanhamento = await contexto.AcompanhamentosJogos.SingleAsync();
        Assert.Equal(segunda, acompanhamento.JogoId);
        Assert.NotNull(acompanhamento.PosseJogoId);
    }

    [Fact]
    public async Task UnirComFichaQueNaoEstaNaListaEhRecusado()
    {
        await CriarJogoAsync("Hades", "PC");
        var outro = await CriarJogoAsync("Celeste");
        var csv = Csv("Hades;PC;2021;;;;");
        var analise = await AnalisarAsync(csv);

        await Assert.ThrowsAsync<ImportacaoZeradosException>(() =>
            ImportarAsync(csv, analise, new DecisaoLinhaZeradoRequest(2, "Unir", outro, false)));
    }

    [Fact]
    public async Task UnirPreencheVaziosEPreservaCamposPreenchidos()
    {
        var jogoId = await CriarJogoAsync("Hades", "Steam", registro =>
        {
            registro.Status = StatusAcompanhamentoJogo.NaoTerminado;
            registro.DataStatus = new DateTime(2020, 9, 17);
            registro.TempoEmHoras = 30;
        });
        var csv = Csv("Hades;Steam;10/02/2021;45;40;49;");

        var analise = await AnalisarAsync(csv);

        var candidato = analise.Linhas.Single().Candidatos.Single();
        Assert.Equal("Unir", analise.Linhas.Single().AcaoSugerida);
        Assert.Equal(["Status", "Data em que zerou", "Conquistas"], candidato.Alteracoes.Select(item => item.Campo));
        var conflito = Assert.Single(candidato.Conflitos);
        Assert.Equal("Horas", conflito.Campo);
        Assert.Equal("30 h", conflito.Atual);
        Assert.Equal("45 h", conflito.Arquivo);

        var resultado = await ImportarAsync(csv, analise, new DecisaoLinhaZeradoRequest(2, "Unir", jogoId, false));

        Assert.Equal(1, resultado.Unidos);
        await using var contexto = _banco.NovoContexto();
        var final = await contexto.AcompanhamentosJogos.SingleAsync();
        Assert.Equal(StatusAcompanhamentoJogo.Zerado, final.Status);
        Assert.Equal(new DateTime(2021, 2, 10), final.DataStatus);
        Assert.Equal(30m, final.TempoEmHoras);
        Assert.Equal(40, final.ConquistasObtidas);
        Assert.Equal(49, final.ConquistasPossiveis);
        Assert.Equal(1, await contexto.Jogos.CountAsync());
    }

    [Fact]
    public async Task UnirSubstituiDivergentesSoQuandoPedido()
    {
        var jogoId = await CriarJogoAsync("Hades", "Steam", registro =>
        {
            registro.Status = StatusAcompanhamentoJogo.Dropado;
            registro.DataStatus = new DateTime(2020, 9, 17);
            registro.TempoEmHoras = 30;
        });
        var csv = Csv("Hades;Steam;10/02/2021;45;;;");
        var analise = await AnalisarAsync(csv);
        Assert.Equal(3, analise.Linhas.Single().Candidatos.Single().Conflitos.Count);

        await ImportarAsync(csv, analise, new DecisaoLinhaZeradoRequest(2, "Unir", jogoId, true));

        await using var contexto = _banco.NovoContexto();
        var final = await contexto.AcompanhamentosJogos.SingleAsync();
        Assert.Equal(StatusAcompanhamentoJogo.Zerado, final.Status);
        Assert.Equal(new DateTime(2021, 2, 10), final.DataStatus);
        Assert.Equal(45m, final.TempoEmHoras);
    }

    [Fact]
    public async Task UnirEmPlataformaNovaAcrescentaAcompanhamentoNaMesmaFicha()
    {
        var jogoId = await CriarJogoAsync("Hollow Knight", "PC", registro => registro.Status = StatusAcompanhamentoJogo.Zerado);
        var csv = Csv("Hollow Knight;Switch;2022;;;;");

        var resultado = await ImportarComSugestoesAsync(csv);

        Assert.Equal(1, resultado.Unidos);
        await using var contexto = _banco.NovoContexto();
        Assert.Equal(1, await contexto.Jogos.CountAsync());
        var noSwitch = await contexto.AcompanhamentosJogos.Include(item => item.Canal).SingleAsync(item => item.Canal.Nome == "Switch");
        Assert.Equal(jogoId, noSwitch.JogoId);
        Assert.Null(noSwitch.PosseJogoId);
    }

    [Fact]
    public async Task ManterSeparadoCriaFichaNovaSemTocarNaExistente()
    {
        var existente = await CriarJogoAsync("Doom", "PC", registro =>
        {
            registro.Status = StatusAcompanhamentoJogo.Zerado;
            registro.DataStatus = new DateTime(1994, 1, 1);
        });
        var csv = Csv("Doom;PC;2016;12;;;");

        var resultado = await ImportarComSugestoesAsync(csv, new DecisaoLinhaZeradoRequest(2, "ManterSeparado", null, false));

        Assert.Equal(1, resultado.MantidosSeparados);
        Assert.Equal(0, resultado.Unidos);
        await using var contexto = _banco.NovoContexto();
        Assert.Equal(2, await contexto.Jogos.CountAsync());
        var original = await contexto.AcompanhamentosJogos.SingleAsync(item => item.JogoId == existente);
        Assert.Equal(new DateTime(1994, 1, 1), original.DataStatus);
        Assert.Null(original.TempoEmHoras);
        var separado = await contexto.AcompanhamentosJogos.SingleAsync(item => item.JogoId != existente);
        Assert.Equal(new DateTime(2016, 1, 1), separado.DataStatus);
        Assert.Equal(12m, separado.TempoEmHoras);
    }

    [Fact]
    public async Task ReimportarOMesmoArquivoNaoDuplica()
    {
        var doom = await CriarJogoAsync("Doom", "PC", registro =>
        {
            registro.Status = StatusAcompanhamentoJogo.Zerado;
            registro.DataStatus = new DateTime(1994, 1, 1);
        });
        await CriarJogoAsync("Dark Souls III", "Steam");
        var csv = Csv(
            "Hades;PC;10/02/2021;45;40;49;1145360",
            "Doom;PC;2016;12;;;",
            "Dark Souls III;Steam;2020;;;;",
            "Celeste;Switch;2019;;;;",
            "Celeste;Switch;2019;;;;",
            ";PC;2020;;;;");
        var primeira = await ImportarComSugestoesAsync(csv, new DecisaoLinhaZeradoRequest(3, "ManterSeparado", null, false));
        Assert.Equal((2, 1, 1, 1, 1), (primeira.Importados, primeira.Unidos, primeira.MantidosSeparados, primeira.Ignorados, primeira.Invalidos));
        var antes = await ContarAsync();

        var analise = await AnalisarAsync(csv);
        Assert.Equal(4, analise.Contagem.JaRegistrados);
        Assert.Equal(0, analise.Contagem.ParaDecidir);
        Assert.Equal(0, analise.Contagem.Novos);
        Assert.Equal(doom, analise.Linhas.Single(linha => linha.Linha == 3).Candidatos[0].JogoId);
        var segunda = await ImportarComSugestoesAsync(csv);

        Assert.Equal((0, 0, 0, 5, 1), (segunda.Importados, segunda.Unidos, segunda.MantidosSeparados, segunda.Ignorados, segunda.Invalidos));
        Assert.Equal(antes, await ContarAsync());
    }

    [Fact]
    public async Task ArquivoSemColunaObrigatoriaNaoGravaNada()
    {
        const string csv = "Jogo;Horas\nHades;45\n";

        var analise = await AnalisarAsync(csv);

        Assert.Contains(analise.ErrosArquivo, erro => erro.Contains("plataforma"));
        Assert.Contains(analise.ErrosArquivo, erro => erro.Contains("data ou o ano"));
        Assert.Empty(analise.Linhas);
        await Assert.ThrowsAsync<ImportacaoZeradosException>(() => ImportarAsync(csv, analise));
        Assert.Equal((0, 0, 0, 0, 0), await ContarAsync());
    }

    [Fact]
    public async Task MapeamentoComColunaRepetidaEhRecusado()
    {
        var analise = await AnalisarAsync(Csv("Hades;PC;2021;;;;"), new MapeamentoZeradosRequest(0, 0, 2, null, null, null, null, null));

        Assert.Contains(analise.ErrosArquivo, erro => erro.Contains("mesma coluna"));
    }

    [Fact]
    public async Task LinhasInvalidasSaoListadasEContadasSemImpedirAsValidas()
    {
        var csv = Csv(
            "Hades;PC;31/02/2021;;;;",
            "Celeste;;2019;;;;",
            "Hollow Knight;PC;2018;muitas;;;",
            "Ori;Xbox;2020;10;51;50;",
            "Portal 2;Steam;2011;;;;abc",
            "Inside;PC;2016;3;;;");

        var analise = await AnalisarAsync(csv);

        Assert.Equal(5, analise.Contagem.Invalidos);
        Assert.All(analise.Linhas.Where(linha => linha.Situacao == "Invalido"), linha => Assert.NotEmpty(linha.Erros));
        var resultado = await ImportarComSugestoesAsync(csv);
        Assert.Equal(1, resultado.Importados);
        Assert.Equal(5, resultado.Invalidos);
        Assert.Equal(1, (await ContarAsync()).Jogos);
    }

    [Fact]
    public async Task PreviaDesatualizadaNaoGrava()
    {
        var csv = Csv("Hades;PC;2021;;;;");
        var analise = await AnalisarAsync(csv);
        await CriarJogoAsync("Hades", "PC");

        await Assert.ThrowsAsync<ImportacaoZeradosDesatualizadaException>(() =>
            ImportarAsync(csv, analise, new DecisaoLinhaZeradoRequest(2, "Importar", null, false)));
        Assert.Equal(0, (await ContarAsync()).Acompanhamentos);
    }

    [Fact]
    public async Task FalhaAoGravarDesfazAImportacaoInteira()
    {
        await using (var contexto = _banco.NovoContexto())
        {
            await contexto.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER falha_simulada BEFORE INSERT ON "Jogos"
                WHEN NEW."Titulo" = 'Celeste'
                BEGIN SELECT RAISE(ABORT, 'falha simulada'); END;
                """);
        }

        var csv = Csv("Hades;PC;2021;45;;;", "Celeste;Switch;2019;13;;;");

        await Assert.ThrowsAnyAsync<Exception>(() => ImportarComSugestoesAsync(csv));

        Assert.Equal((0, 0, 0, 0, 0), await ContarAsync());
    }

    [Fact]
    public async Task DuasLinhasNoMesmoJogoEPlataformaSaoRecusadas()
    {
        var jogoId = await CriarJogoAsync("Dark Souls III", "Steam");
        var csv = Csv("Dark Souls III;Steam;2020;;;;", "Dark Souls III Deluxe Edition;Steam;2021;;;;");
        var analise = await AnalisarAsync(csv);

        var erro = await Assert.ThrowsAsync<ImportacaoZeradosException>(() => ImportarAsync(csv, analise,
            new DecisaoLinhaZeradoRequest(2, "Unir", jogoId, false),
            new DecisaoLinhaZeradoRequest(3, "Unir", jogoId, false)));

        Assert.Contains("mesmo jogo e plataforma", erro.Message);
        Assert.Equal(0, (await ContarAsync()).Acompanhamentos);
    }

    [Fact]
    public async Task AppIdDaSteamUneMesmoComTituloDiferenteECriaVinculoParaOsNovos()
    {
        var vinculado = await CriarJogoAsync("The Witcher 3", "Steam");
        await using (var contexto = _banco.NovoContexto())
        {
            contexto.VinculosSteamJogos.Add(new VinculoSteamJogo { AppId = 292030, JogoId = vinculado });
            contexto.PendenciasVinculoSteam.Add(new PendenciaVinculoSteam
            {
                AppId = 620, NomeSteam = "Portal 2", CriadaEm = DateTime.UtcNow
            });
            await contexto.SaveChangesAsync();
        }

        var csv = Csv(
            "The Witcher 3: Wild Hunt - Game of the Year;Steam;2016;;;;292030",
            "Hades;Steam;2021;;;;1145360",
            "Portal 2;Steam;2011;;;;620");

        var analise = await AnalisarAsync(csv);
        var witcher = analise.Linhas.Single(linha => linha.Linha == 2);
        Assert.False(witcher.Ambigua);
        Assert.Equal("Identificador", witcher.Candidatos.Single().Motivo);
        Assert.Equal(vinculado, witcher.JogoSugeridoId);

        var resultado = await ImportarComSugestoesAsync(csv);

        Assert.Equal(1, resultado.Unidos);
        Assert.Equal(2, resultado.Importados);
        Assert.Equal(1, resultado.VinculosSteamCriados);
        await using var verificacao = _banco.NovoContexto();
        var hades = await verificacao.Jogos.SingleAsync(item => item.Titulo == "Hades");
        Assert.True(await verificacao.VinculosSteamJogos.AnyAsync(item => item.AppId == 1145360 && item.JogoId == hades.Id));
        Assert.False(await verificacao.VinculosSteamJogos.AnyAsync(item => item.AppId == 620));
    }
}
