using gamelife_api.Integracoes.Steam;
using gamelife_api.Models;
using gamelife_api.Models.Steam;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Tests.Steam;

public sealed class SincronizacaoSteamServiceTests : IDisposable
{
    private const string ContaA = "76561198000000001";
    private const string ContaB = "76561198000000002";
    private static readonly DateTime Ontem = DateTime.UtcNow.AddDays(-1);

    private readonly BancoSqliteEmMemoria _banco = new();
    private readonly SteamClienteFalso _steam = new();
    private readonly TravaSincronizacaoSteam _trava = new();

    public SincronizacaoSteamServiceTests()
    {
        using var contexto = _banco.NovoContexto();
        contexto.ContasSteam.AddRange(
            new ContaSteam { SteamId = ContaA, Apelido = "Principal" },
            new ContaSteam { SteamId = ContaB, Apelido = "Secundária" });
        contexto.SaveChanges();
    }

    private async Task<gamelife_api.Contracts.ResultadoSincronizacaoSteamResponse> SincronizarAsync()
    {
        await using var contexto = _banco.NovoContexto();
        return await new SincronizacaoSteamService(contexto, _steam, _trava).SincronizarAsync(CancellationToken.None);
    }

    [Fact]
    public async Task MesmoJogoNasDuasContasViraUmaFichaComTempoSomado()
    {
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Portal 2", 60, Ontem));
        _steam.Biblioteca(ContaB, new JogoSteam(10, "Portal 2", 30, Ontem));

        var resultado = await SincronizarAsync();

        await using var contexto = _banco.NovoContexto();
        var jogo = await contexto.Jogos.SingleAsync();
        Assert.Equal("Portal 2", jogo.Titulo);
        Assert.Equal(1, await contexto.VinculosSteamJogos.CountAsync());
        var posse = await contexto.PossesJogos.Include(item => item.Canal).SingleAsync();
        Assert.Equal("Steam", posse.Canal.Nome);
        Assert.True(posse.CompraDigital);
        Assert.Equal(2, await contexto.DadosContasSteamJogos.CountAsync());
        var acompanhamento = await contexto.AcompanhamentosJogos.SingleAsync();
        Assert.Equal(1.5m, acompanhamento.TempoEmHoras);
        Assert.Equal(posse.Id, acompanhamento.PosseJogoId);
        Assert.Equal(1, resultado.JogosCriados);
        Assert.All(resultado.Contas, conta => Assert.Null(conta.Erro));
    }

    [Fact]
    public async Task JogoCadastradoAMaoEhVinculadoSemDuplicar()
    {
        await using (var contexto = _banco.NovoContexto())
        {
            var canal = new Canal { Nome = "STEAM", PermitePosse = true };
            contexto.PossesJogos.Add(new PosseJogo
            {
                Jogo = new Jogo { Titulo = "Dark Souls III" },
                Canal = canal,
                MidiaFisica = false,
                CompraDigital = false,
                PorAssinatura = true
            });
            await contexto.SaveChangesAsync();
        }

        _steam.Biblioteca(ContaA, new JogoSteam(374320, "DARK SOULS™ III", 600, Ontem));

        var resultado = await SincronizarAsync();

        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(1, await verificacao.Jogos.CountAsync());
        Assert.Equal(1, await verificacao.Canais.CountAsync());
        var posse = await verificacao.PossesJogos.SingleAsync();
        Assert.True(posse.CompraDigital);
        Assert.True(posse.PorAssinatura);
        Assert.Equal(1, resultado.VinculosAutomaticos);
        Assert.Equal(0, resultado.PossesCriadas);
    }

    [Fact]
    public async Task SincronizarNaoAlteraStatusNemReduzTempoManual()
    {
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Celeste", 120, Ontem));
        await SincronizarAsync();
        await using (var contexto = _banco.NovoContexto())
        {
            var acompanhamento = await contexto.AcompanhamentosJogos.SingleAsync();
            acompanhamento.Status = StatusAcompanhamentoJogo.Zerado;
            acompanhamento.TempoEmHoras = 50;
            await contexto.SaveChangesAsync();
        }

        await SincronizarAsync();

        await using var verificacao = _banco.NovoContexto();
        var final = await verificacao.AcompanhamentosJogos.SingleAsync();
        Assert.Equal(StatusAcompanhamentoJogo.Zerado, final.Status);
        Assert.Equal(50m, final.TempoEmHoras);
    }

    [Fact]
    public async Task JogoNuncaAbertoGanhaPosseMasNaoAcompanhamento()
    {
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Backlog Eterno", 0, null));

        await SincronizarAsync();

        await using var contexto = _banco.NovoContexto();
        Assert.Equal(1, await contexto.PossesJogos.CountAsync());
        Assert.Equal(0, await contexto.AcompanhamentosJogos.CountAsync());
        Assert.Empty(_steam.ConquistasConsultadas);
    }

    [Fact]
    public async Task FalhaEmUmaContaNaoImpedeAOutra()
    {
        _steam.ContasComFalha.Add(ContaB);
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Portal 2", 60, Ontem));

        var resultado = await SincronizarAsync();

        Assert.Null(resultado.Contas.Single(conta => conta.Apelido == "Principal").Erro);
        Assert.Contains("públicos", resultado.Contas.Single(conta => conta.Apelido == "Secundária").Erro);
        await using var contexto = _banco.NovoContexto();
        Assert.Equal(1, await contexto.Jogos.CountAsync());
        Assert.NotNull((await contexto.ContasSteam.SingleAsync(conta => conta.SteamId == ContaA)).UltimaSincronizacao);
        Assert.Null((await contexto.ContasSteam.SingleAsync(conta => conta.SteamId == ContaB)).UltimaSincronizacao);
    }

    [Fact]
    public async Task ConquistasUsamAContaMaisAvancada()
    {
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Hollow Knight", 600, Ontem));
        _steam.Biblioteca(ContaB, new JogoSteam(10, "Hollow Knight", 60, Ontem));
        _steam.Conquistas[(ContaA, 10)] = new ConquistasSteam(40, 63, Ontem);
        _steam.Conquistas[(ContaB, 10)] = new ConquistasSteam(5, 63, Ontem);

        await SincronizarAsync();

        await using var contexto = _banco.NovoContexto();
        var acompanhamento = await contexto.AcompanhamentosJogos.SingleAsync();
        Assert.Equal(40, acompanhamento.ConquistasObtidas);
        Assert.Equal(63, acompanhamento.ConquistasPossiveis);
        Assert.Equal(0, await contexto.Conquistas.CountAsync());
    }

    [Fact]
    public async Task SoReleConquistasDeJogosAbertosDesdeALeitura()
    {
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Celeste", 60, Ontem), new JogoSteam(20, "Hades", 60, Ontem));
        await SincronizarAsync();
        Assert.Equal(2, _steam.ConquistasConsultadas.Count);

        _steam.ConquistasConsultadas.Clear();
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Celeste", 90, DateTime.UtcNow.AddMinutes(5)), new JogoSteam(20, "Hades", 60, Ontem));
        await SincronizarAsync();

        Assert.Equal([(ContaA, 10)], _steam.ConquistasConsultadas);
    }

    [Fact]
    public async Task CemPorCentoViraConquistaUmaUnicaVez()
    {
        var concluidoEm = new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Celeste", 600, Ontem));
        _steam.Biblioteca(ContaB, new JogoSteam(10, "Celeste", 900, Ontem));
        _steam.Conquistas[(ContaA, 10)] = new ConquistasSteam(32, 32, concluidoEm);
        _steam.Conquistas[(ContaB, 10)] = new ConquistasSteam(32, 32, concluidoEm.AddDays(5));

        var primeira = await SincronizarAsync();
        await SincronizarAsync();

        await using var contexto = _banco.NovoContexto();
        var conquista = await contexto.Conquistas.SingleAsync();
        Assert.Equal(SincronizacaoSteamService.TipoConquistaCemPorCento, conquista.Tipo);
        Assert.Equal("100% em Celeste", conquista.Titulo);
        Assert.Equal(concluidoEm, conquista.DesbloqueadaEm);
        Assert.Equal(1, primeira.JogosCompletados);
    }

    [Fact]
    public async Task ListaDesejosNaoDuplicaEntreContasNemComOQueJaExiste()
    {
        await using (var contexto = _banco.NovoContexto())
        {
            contexto.ItensListaDesejos.Add(new ItemListaDesejos { Jogo = new Jogo { Titulo = "Silksong" }, CriadoEm = DateTime.UtcNow });
            await contexto.SaveChangesAsync();
        }

        _steam.NomesApps[100] = "Hollow Knight: Silksong";
        _steam.NomesApps[200] = "Silksong";
        _steam.NomesApps[300] = "Hades II";
        _steam.Desejos[ContaA] = [300, 200];
        _steam.Desejos[ContaB] = [300];

        var resultado = await SincronizarAsync();

        await using var verificacao = _banco.NovoContexto();
        var desejos = await verificacao.ItensListaDesejos.Include(item => item.Jogo).OrderBy(item => item.Jogo.Titulo).ToListAsync();
        Assert.Equal(["Hades II", "Silksong"], desejos.Select(item => item.Jogo.Titulo));
        Assert.Equal(1, resultado.DesejosAdicionados);
    }

    [Fact]
    public async Task JogoDaBibliotecaNaoEntraNaListaDeDesejos()
    {
        _steam.Biblioteca(ContaA, new JogoSteam(10, "Portal 2", 60, Ontem));
        _steam.Desejos[ContaB] = [10];

        await SincronizarAsync();

        await using var contexto = _banco.NovoContexto();
        Assert.Equal(0, await contexto.ItensListaDesejos.CountAsync());
    }

    [Fact]
    public async Task EdicaoParecidaVaiParaRevisaoEDepoisDeVinculadaGanhaPosse()
    {
        int jogoId;
        await using (var contexto = _banco.NovoContexto())
        {
            var jogo = new Jogo { Titulo = "The Witcher 3: Wild Hunt" };
            contexto.Jogos.Add(jogo);
            await contexto.SaveChangesAsync();
            jogoId = jogo.Id;
        }

        _steam.Biblioteca(ContaA, new JogoSteam(292030, "The Witcher 3: Wild Hunt - Game of the Year Edition", 6000, Ontem));

        var resultado = await SincronizarAsync();
        Assert.Equal(1, resultado.PendenciasCriadas);

        int pendenciaId;
        await using (var contexto = _banco.NovoContexto())
        {
            Assert.Equal(0, await contexto.PossesJogos.CountAsync());
            var pendencia = await contexto.PendenciasVinculoSteam.SingleAsync();
            Assert.Equal(jogoId, pendencia.JogoSugeridoId);
            pendenciaId = pendencia.Id;
        }

        // Sincronizar de novo não cria outra pendência.
        Assert.Equal(0, (await SincronizarAsync()).PendenciasCriadas);

        await using (var contexto = _banco.NovoContexto())
            await new SincronizacaoSteamService(contexto, _steam, _trava).VincularPendenciaAsync(pendenciaId, jogoId, CancellationToken.None);

        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(1, await verificacao.Jogos.CountAsync());
        Assert.Equal(SituacaoPendenciaSteam.Resolvida, (await verificacao.PendenciasVinculoSteam.SingleAsync()).Situacao);
        Assert.Equal(jogoId, (await verificacao.PossesJogos.SingleAsync()).JogoId);
        Assert.Equal(100m, (await verificacao.AcompanhamentosJogos.SingleAsync()).TempoEmHoras);
    }

    [Fact]
    public async Task PendenciaIgnoradaNaoVoltaNaProximaSincronizacao()
    {
        await using (var contexto = _banco.NovoContexto())
        {
            contexto.Jogos.Add(new Jogo { Titulo = "Dark Souls III" });
            await contexto.SaveChangesAsync();
        }

        _steam.Biblioteca(ContaA, new JogoSteam(1, "Dark Souls III - Deluxe Edition", 10, Ontem));
        await SincronizarAsync();
        await using (var contexto = _banco.NovoContexto())
        {
            var id = (await contexto.PendenciasVinculoSteam.SingleAsync()).Id;
            await new SincronizacaoSteamService(contexto, _steam, _trava).IgnorarPendenciaAsync(id, CancellationToken.None);
        }

        var resultado = await SincronizarAsync();

        Assert.Equal(0, resultado.PendenciasCriadas);
        await using var verificacao = _banco.NovoContexto();
        Assert.Equal(1, await verificacao.PendenciasVinculoSteam.CountAsync());
    }

    [Fact]
    public async Task SemContasCadastradasAvisa()
    {
        await using (var contexto = _banco.NovoContexto())
        {
            contexto.ContasSteam.RemoveRange(contexto.ContasSteam);
            await contexto.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<SteamIntegracaoException>(SincronizarAsync);
    }

    [Fact]
    public async Task SegundaSincronizacaoSimultaneaNaMesmaAplicacaoEhRecusada()
    {
        _steam.Iniciou = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _steam.Liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var primeira = SincronizarAsync();
        await _steam.Iniciou.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var erro = await Assert.ThrowsAsync<SteamIntegracaoException>(SincronizarAsync);

        _steam.Liberar.SetResult();
        await primeira;
        Assert.Contains("em andamento", erro.Message);
    }

    // Regressão: a trava era um campo estático e bloqueava sincronizações de outras
    // instâncias do processo, deixando a suíte instável quando os testes rodavam em paralelo.
    [Fact]
    public async Task SincronizacaoEmAndamentoNaoBloqueiaOutraAplicacao()
    {
        _steam.Iniciou = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _steam.Liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var primeira = SincronizarAsync();
        await _steam.Iniciou.Task.WaitAsync(TimeSpan.FromSeconds(10));

        using var outroBanco = new BancoSqliteEmMemoria();
        await using (var contexto = outroBanco.NovoContexto())
        {
            contexto.ContasSteam.Add(new ContaSteam { SteamId = ContaA, Apelido = "Outra" });
            await contexto.SaveChangesAsync();
        }
        var outroSteam = new SteamClienteFalso().Biblioteca(ContaA, new JogoSteam(10, "Portal 2", 60, Ontem));
        await using (var contexto = outroBanco.NovoContexto())
        {
            var resultado = await new SincronizacaoSteamService(contexto, outroSteam, new TravaSincronizacaoSteam())
                .SincronizarAsync(CancellationToken.None);
            Assert.NotNull(resultado);
        }

        _steam.Liberar.SetResult();
        await primeira;
    }

    public void Dispose() => _banco.Dispose();
}
