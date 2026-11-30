using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Models;
using gamelife_api.Models.Steam;
using gamelife_api.Services;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Integracoes.Steam;

/// <summary>
/// Orquestra a importação da Steam: lê as contas, consulta a Steam pelo cliente,
/// decide o vínculo de cada AppID e grava posses, acompanhamentos, conquistas e desejos.
/// Regra de ouro: a sincronização nunca apaga nem reduz dados do usuário.
/// </summary>
public sealed class SincronizacaoSteamService
{
    public const string NomeCanalSteam = "Steam";
    public const string TipoConquistaCemPorCento = "100% Steam";

    // Uma sincronização por vez, mesmo se o botão for clicado duas vezes.
    private static readonly SemaphoreSlim Exclusao = new(1, 1);

    private readonly GameLifeDbContext _contexto;
    private readonly ISteamWebApiClient _steam;

    public SincronizacaoSteamService(GameLifeDbContext contexto, ISteamWebApiClient steam)
    {
        _contexto = contexto;
        _steam = steam;
    }

    public async Task<ResultadoSincronizacaoSteamResponse> SincronizarAsync(CancellationToken cancellationToken)
    {
        if (!await Exclusao.WaitAsync(TimeSpan.Zero, cancellationToken))
            throw new SteamIntegracaoException("Já existe uma sincronização da Steam em andamento.");

        try
        {
            return await SincronizarCoreAsync(cancellationToken);
        }
        finally
        {
            Exclusao.Release();
        }
    }

    private async Task<ResultadoSincronizacaoSteamResponse> SincronizarCoreAsync(CancellationToken cancellationToken)
    {
        var contas = await _contexto.ContasSteam.OrderBy(conta => conta.Id).ToListAsync(cancellationToken);
        if (contas.Count == 0)
            throw new SteamIntegracaoException("Cadastre ao menos uma conta Steam antes de sincronizar.");

        var agora = DateTime.UtcNow;
        var placar = new Placar();
        var resultados = new Dictionary<int, ResultadoConta>();
        var canal = await GarantirCanalSteamAsync(cancellationToken);
        var resolvedor = await CriarResolvedorAsync(cancellationToken);

        // 1. Biblioteca de cada conta: grava os dados por conta e junta os AppIDs.
        var nomesPorAppId = new Dictionary<int, string>();
        foreach (var conta in contas)
        {
            var resultado = resultados[conta.Id] = new ResultadoConta(conta);
            try
            {
                var biblioteca = await _steam.ObterBibliotecaAsync(conta.SteamId, cancellationToken);
                resultado.Jogos = biblioteca.Count;
                await GravarDadosDaContaAsync(conta, biblioteca, agora, cancellationToken);
                foreach (var jogo in biblioteca)
                    nomesPorAppId.TryAdd(jogo.AppId, jogo.Nome);
            }
            catch (SteamChaveAusenteException) { throw; }
            catch (SteamChaveInvalidaException) { throw; }
            catch (SteamIntegracaoException excecao)
            {
                resultado.Erro = excecao.Message;
            }
        }

        await _contexto.SaveChangesAsync(cancellationToken);

        // 2. Vínculo de cada AppID com uma ficha.
        foreach (var (appId, nome) in nomesPorAppId.OrderBy(item => item.Key))
            await ResolverAsync(resolvedor, appId, nome, OrigemPendenciaSteam.Biblioteca, placar, agora, cancellationToken);

        // 3. Conquistas, só para jogos abertos desde a última leitura.
        foreach (var conta in contas.Where(conta => resultados[conta.Id].Erro is null))
            await LerConquistasAsync(conta, agora, placar, cancellationToken);

        await _contexto.SaveChangesAsync(cancellationToken);

        // 4. Posse, acompanhamento e 100% por ficha (já somando as contas).
        var jogosAfetados = await JogosComDadosSteamAsync(cancellationToken);
        foreach (var jogoId in jogosAfetados)
            await AplicarNaFichaAsync(jogoId, canal, placar, cancellationToken);

        await _contexto.SaveChangesAsync(cancellationToken);

        // 5. Lista de desejos.
        var appIdsPossuidos = await _contexto.DadosContasSteamJogos
            .Select(dado => dado.AppId).Distinct().ToListAsync(cancellationToken);
        var desejados = new SortedSet<int>();
        foreach (var conta in contas.Where(conta => resultados[conta.Id].Erro is null))
        {
            try
            {
                var lista = await _steam.ObterListaDesejosAsync(conta.SteamId, cancellationToken);
                resultados[conta.Id].Desejos = lista.Count;
                desejados.UnionWith(lista);
            }
            catch (SteamIntegracaoException excecao)
            {
                resultados[conta.Id].Erro = "Lista de desejos: " + excecao.Message;
            }
        }

        desejados.ExceptWith(appIdsPossuidos);
        foreach (var appId in desejados)
            await ImportarDesejoAsync(resolvedor, appId, placar, agora, cancellationToken);

        foreach (var conta in contas.Where(conta => resultados[conta.Id].Erro is null))
            conta.UltimaSincronizacao = agora;

        await _contexto.SaveChangesAsync(cancellationToken);

        return new ResultadoSincronizacaoSteamResponse(
            resultados.Values.Select(item => item.ParaResposta()).ToArray(),
            placar.JogosCriados,
            placar.VinculosAutomaticos,
            placar.PendenciasCriadas,
            placar.PossesCriadas,
            placar.DesejosAdicionados,
            placar.ConquistasLidas,
            placar.JogosCompletados,
            placar.Falhas,
            agora);
    }

    /// <summary>Resolve uma pendência ligando o AppID a uma ficha existente.</summary>
    public async Task VincularPendenciaAsync(int pendenciaId, int jogoId, CancellationToken cancellationToken)
    {
        var pendencia = await ObterPendenciaAbertaAsync(pendenciaId, cancellationToken);
        if (!await _contexto.Jogos.AnyAsync(jogo => jogo.Id == jogoId, cancellationToken))
            throw new SteamIntegracaoException("O jogo escolhido não existe.");
        await ConcluirPendenciaAsync(pendencia, jogoId, cancellationToken);
    }

    /// <summary>Resolve uma pendência criando uma ficha nova com o nome da Steam.</summary>
    public async Task<int> CriarJogoDaPendenciaAsync(int pendenciaId, CancellationToken cancellationToken)
    {
        var pendencia = await ObterPendenciaAbertaAsync(pendenciaId, cancellationToken);
        var jogo = new Jogo { Titulo = Limitar(pendencia.NomeSteam, 200) };
        _contexto.Jogos.Add(jogo);
        await _contexto.SaveChangesAsync(cancellationToken);
        await ConcluirPendenciaAsync(pendencia, jogo.Id, cancellationToken);
        return jogo.Id;
    }

    public async Task IgnorarPendenciaAsync(int pendenciaId, CancellationToken cancellationToken)
    {
        var pendencia = await ObterPendenciaAbertaAsync(pendenciaId, cancellationToken);
        pendencia.Situacao = SituacaoPendenciaSteam.Ignorada;
        await _contexto.SaveChangesAsync(cancellationToken);
    }

    private async Task ConcluirPendenciaAsync(PendenciaVinculoSteam pendencia, int jogoId, CancellationToken cancellationToken)
    {
        if (!await _contexto.VinculosSteamJogos.AnyAsync(item => item.AppId == pendencia.AppId, cancellationToken))
            _contexto.VinculosSteamJogos.Add(new VinculoSteamJogo { AppId = pendencia.AppId, JogoId = jogoId });

        // O mesmo AppID pode estar pendente pela biblioteca e pela lista de desejos.
        var irmas = await _contexto.PendenciasVinculoSteam
            .Where(item => item.AppId == pendencia.AppId && item.Situacao == SituacaoPendenciaSteam.Pendente)
            .ToListAsync(cancellationToken);
        foreach (var item in irmas)
            item.Situacao = SituacaoPendenciaSteam.Resolvida;

        await _contexto.SaveChangesAsync(cancellationToken);

        var placar = new Placar();
        if (irmas.Any(item => item.Origem == OrigemPendenciaSteam.Biblioteca))
            await AplicarNaFichaAsync(jogoId, await GarantirCanalSteamAsync(cancellationToken), placar, cancellationToken);
        if (irmas.Any(item => item.Origem == OrigemPendenciaSteam.ListaDesejos))
            await GarantirDesejoAsync(jogoId, DateTime.UtcNow, placar, cancellationToken);

        await _contexto.SaveChangesAsync(cancellationToken);
    }

    private async Task<PendenciaVinculoSteam> ObterPendenciaAbertaAsync(int id, CancellationToken cancellationToken) =>
        await _contexto.PendenciasVinculoSteam
            .SingleOrDefaultAsync(item => item.Id == id && item.Situacao == SituacaoPendenciaSteam.Pendente, cancellationToken)
        ?? throw new KeyNotFoundException("Pendência não encontrada ou já resolvida.");

    private async Task<Canal> GarantirCanalSteamAsync(CancellationToken cancellationToken)
    {
        var canais = await _contexto.Canais.ToListAsync(cancellationToken);
        var canal = canais.FirstOrDefault(item => ChaveTexto.NormalizarChave(item.Nome) == "STEAM");
        if (canal is null)
        {
            canal = new Canal { Nome = NomeCanalSteam, PermitePosse = true, PermitePreco = true };
            _contexto.Canais.Add(canal);
            await _contexto.SaveChangesAsync(cancellationToken);
        }
        else if (!canal.PermitePosse)
        {
            canal.PermitePosse = true;
        }

        return canal;
    }

    private async Task<ResolvedorJogoSteam> CriarResolvedorAsync(CancellationToken cancellationToken)
    {
        var jogos = await _contexto.Jogos.AsNoTracking()
            .Select(jogo => new { jogo.Id, jogo.Titulo }).ToListAsync(cancellationToken);
        var vinculos = await _contexto.VinculosSteamJogos.AsNoTracking()
            .ToDictionaryAsync(item => item.AppId, item => item.JogoId, cancellationToken);
        var emEspera = await _contexto.PendenciasVinculoSteam.AsNoTracking()
            .Where(item => item.Situacao != SituacaoPendenciaSteam.Resolvida)
            .Select(item => item.AppId).Distinct().ToListAsync(cancellationToken);

        return new ResolvedorJogoSteam(
            jogos.Select(jogo => (jogo.Id, jogo.Titulo)),
            vinculos,
            emEspera.ToHashSet());
    }

    private async Task GravarDadosDaContaAsync(
        ContaSteam conta, IReadOnlyList<JogoSteam> biblioteca, DateTime agora, CancellationToken cancellationToken)
    {
        var existentes = await _contexto.DadosContasSteamJogos
            .Where(dado => dado.ContaSteamId == conta.Id)
            .ToDictionaryAsync(dado => dado.AppId, cancellationToken);

        foreach (var jogo in biblioteca)
        {
            if (!existentes.TryGetValue(jogo.AppId, out var dado))
            {
                dado = new DadosContaSteamJogo { ContaSteamId = conta.Id, AppId = jogo.AppId };
                _contexto.DadosContasSteamJogos.Add(dado);
                existentes[jogo.AppId] = dado;
            }

            dado.NomeSteam = Limitar(jogo.Nome, 200);
            dado.MinutosJogados = Math.Max(dado.MinutosJogados, jogo.MinutosJogados);
            dado.UltimaVezJogado = jogo.UltimaVezJogado ?? dado.UltimaVezJogado;
            dado.AtualizadoEm = agora;
        }
    }

    private async Task<int?> ResolverAsync(
        ResolvedorJogoSteam resolvedor,
        int appId,
        string nome,
        OrigemPendenciaSteam origem,
        Placar placar,
        DateTime agora,
        CancellationToken cancellationToken)
    {
        switch (resolvedor.Resolver(appId, nome))
        {
            case DecisaoVinculoSteam.Vincular vincular:
                if (vincular.Automatico)
                {
                    _contexto.VinculosSteamJogos.Add(new VinculoSteamJogo { AppId = appId, JogoId = vincular.JogoId });
                    await _contexto.SaveChangesAsync(cancellationToken);
                    resolvedor.Registrar(appId, vincular.JogoId, titulo: null);
                    placar.VinculosAutomaticos++;
                }
                return vincular.JogoId;

            case DecisaoVinculoSteam.CriarJogo:
                var jogo = new Jogo { Titulo = Limitar(nome, 200) };
                _contexto.Jogos.Add(jogo);
                await _contexto.SaveChangesAsync(cancellationToken);
                _contexto.VinculosSteamJogos.Add(new VinculoSteamJogo { AppId = appId, JogoId = jogo.Id });
                await _contexto.SaveChangesAsync(cancellationToken);
                resolvedor.Registrar(appId, jogo.Id, jogo.Titulo);
                placar.JogosCriados++;
                return jogo.Id;

            case DecisaoVinculoSteam.Revisar revisar:
                _contexto.PendenciasVinculoSteam.Add(new PendenciaVinculoSteam
                {
                    AppId = appId,
                    NomeSteam = Limitar(string.IsNullOrWhiteSpace(nome) ? $"App {appId}" : nome, 200),
                    Origem = origem,
                    JogoSugeridoId = revisar.JogoSugeridoId,
                    CriadaEm = agora
                });
                await _contexto.SaveChangesAsync(cancellationToken);
                resolvedor.MarcarEmEspera(appId);
                placar.PendenciasCriadas++;
                return null;

            default:
                return null;
        }
    }

    private async Task LerConquistasAsync(ContaSteam conta, DateTime agora, Placar placar, CancellationToken cancellationToken)
    {
        var paraLer = await _contexto.DadosContasSteamJogos
            .Where(dado => dado.ContaSteamId == conta.Id && dado.MinutosJogados > 0)
            .Where(dado => dado.ConquistasLidasEm == null ||
                           (dado.UltimaVezJogado != null && dado.UltimaVezJogado > dado.ConquistasLidasEm))
            .OrderBy(dado => dado.AppId)
            .ToListAsync(cancellationToken);

        foreach (var dado in paraLer)
        {
            try
            {
                var conquistas = await _steam.ObterConquistasAsync(conta.SteamId, dado.AppId, cancellationToken);
                dado.ConquistasLidasEm = agora;
                placar.ConquistasLidas++;
                if (conquistas is null) continue;

                dado.ConquistasPossiveis = conquistas.Possiveis;
                dado.ConquistasObtidas = Math.Max(dado.ConquistasObtidas ?? 0, conquistas.Obtidas);
                if (conquistas.Completo && dado.CemPorCentoEm is null)
                    dado.CemPorCentoEm = conquistas.UltimoDesbloqueio ?? agora;
            }
            catch (SteamChaveInvalidaException) { throw; }
            catch (SteamIntegracaoException)
            {
                placar.Falhas++;
            }
        }
    }

    private async Task<List<int>> JogosComDadosSteamAsync(CancellationToken cancellationToken)
    {
        var appIds = _contexto.DadosContasSteamJogos.Select(dado => dado.AppId);
        return await _contexto.VinculosSteamJogos
            .Where(vinculo => appIds.Contains(vinculo.AppId))
            .Select(vinculo => vinculo.JogoId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(cancellationToken);
    }

    private async Task AplicarNaFichaAsync(int jogoId, Canal canal, Placar placar, CancellationToken cancellationToken)
    {
        var appIds = await _contexto.VinculosSteamJogos
            .Where(vinculo => vinculo.JogoId == jogoId)
            .Select(vinculo => vinculo.AppId)
            .ToListAsync(cancellationToken);
        var dados = await _contexto.DadosContasSteamJogos
            .Where(dado => appIds.Contains(dado.AppId))
            .ToListAsync(cancellationToken);
        if (dados.Count == 0) return;

        var posse = await _contexto.PossesJogos
            .SingleOrDefaultAsync(item => item.JogoId == jogoId && item.CanalId == canal.Id, cancellationToken);
        if (posse is null)
        {
            posse = new PosseJogo { JogoId = jogoId, Canal = canal, CompraDigital = true, AdquiridoEm = null };
            _contexto.PossesJogos.Add(posse);
            placar.PossesCriadas++;
        }
        else
        {
            posse.CompraDigital = true;
        }

        var minutos = dados.Sum(dado => dado.MinutosJogados);
        if (minutos > 0)
        {
            var acompanhamento = await _contexto.AcompanhamentosJogos
                .SingleOrDefaultAsync(item => item.JogoId == jogoId && item.CanalId == canal.Id, cancellationToken);
            if (acompanhamento is null)
            {
                acompanhamento = new AcompanhamentoJogo
                {
                    JogoId = jogoId,
                    Canal = canal,
                    Status = StatusAcompanhamentoJogo.NaoTerminado
                };
                _contexto.AcompanhamentosJogos.Add(acompanhamento);
            }

            if (acompanhamento.PosseJogoId is null && acompanhamento.PosseJogo is null)
                acompanhamento.PosseJogo = posse;
            var horas = Math.Round(minutos / 60m, 1, MidpointRounding.AwayFromZero);
            if (acompanhamento.TempoEmHoras is null || horas > acompanhamento.TempoEmHoras)
                acompanhamento.TempoEmHoras = horas;

            var melhor = dados
                .Where(dado => dado.ConquistasPossiveis is > 0)
                .OrderByDescending(dado => dado.ConquistasObtidas ?? 0)
                .ThenByDescending(dado => dado.ConquistasPossiveis)
                .FirstOrDefault();
            if (melhor is not null && (acompanhamento.ConquistasObtidas is null ||
                                       melhor.ConquistasObtidas >= acompanhamento.ConquistasObtidas))
            {
                acompanhamento.ConquistasObtidas = melhor.ConquistasObtidas;
                acompanhamento.ConquistasPossiveis = melhor.ConquistasPossiveis;
            }
        }

        var completoEm = dados.Where(dado => dado.CemPorCentoEm is not null).Min(dado => dado.CemPorCentoEm);
        if (completoEm is not null &&
            !await _contexto.Conquistas.AnyAsync(
                item => item.JogoId == jogoId && item.Tipo == TipoConquistaCemPorCento, cancellationToken))
        {
            var titulo = await _contexto.Jogos.Where(jogo => jogo.Id == jogoId)
                .Select(jogo => jogo.Titulo).SingleAsync(cancellationToken);
            _contexto.Conquistas.Add(new Conquista
            {
                JogoId = jogoId,
                Tipo = TipoConquistaCemPorCento,
                Titulo = Limitar($"100% em {titulo}", 150),
                Descricao = "Todas as conquistas da Steam desbloqueadas.",
                DesbloqueadaEm = completoEm.Value
            });
            placar.JogosCompletados++;
        }
    }

    private async Task ImportarDesejoAsync(
        ResolvedorJogoSteam resolvedor, int appId, Placar placar, DateTime agora, CancellationToken cancellationToken)
    {
        string? nome = null;
        if (!resolvedor.ConheceVinculo(appId) && !resolvedor.EstaEmEspera(appId))
        {
            try
            {
                nome = await _steam.ObterNomeAppAsync(appId, cancellationToken);
            }
            catch (SteamIntegracaoException)
            {
                nome = null;
            }

            if (string.IsNullOrWhiteSpace(nome))
            {
                placar.Falhas++;
                return;
            }
        }

        var jogoId = await ResolverAsync(
            resolvedor, appId, nome ?? string.Empty, OrigemPendenciaSteam.ListaDesejos, placar, agora, cancellationToken);
        if (jogoId is not null)
            await GarantirDesejoAsync(jogoId.Value, agora, placar, cancellationToken);
    }

    private async Task GarantirDesejoAsync(int jogoId, DateTime agora, Placar placar, CancellationToken cancellationToken)
    {
        if (await _contexto.ItensListaDesejos.AnyAsync(item => item.JogoId == jogoId, cancellationToken) ||
            _contexto.ItensListaDesejos.Local.Any(item => item.JogoId == jogoId))
            return;

        _contexto.ItensListaDesejos.Add(new ItemListaDesejos
        {
            JogoId = jogoId,
            Observacao = "Importado da lista de desejos da Steam.",
            CriadoEm = agora
        });
        placar.DesejosAdicionados++;
    }

    private static string Limitar(string valor, int maximo)
    {
        var texto = valor.Trim();
        return texto.Length <= maximo ? texto : texto[..maximo];
    }

    private sealed class Placar
    {
        public int JogosCriados;
        public int VinculosAutomaticos;
        public int PendenciasCriadas;
        public int PossesCriadas;
        public int DesejosAdicionados;
        public int ConquistasLidas;
        public int JogosCompletados;
        public int Falhas;
    }

    private sealed class ResultadoConta(ContaSteam conta)
    {
        public int Jogos;
        public int Desejos;
        public string? Erro;

        public ResultadoContaSteamResponse ParaResposta() =>
            new(conta.Id, conta.Apelido, Jogos, Desejos, Erro);
    }
}
