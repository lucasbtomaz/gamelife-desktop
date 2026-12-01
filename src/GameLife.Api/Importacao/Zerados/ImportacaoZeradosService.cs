using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Models;
using gamelife_api.Models.Steam;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace gamelife_api.Importacao.Zerados;

public class ImportacaoZeradosException(string message) : Exception(message);

/// <summary>A biblioteca ou o arquivo mudou desde a prévia: é preciso gerar a prévia de novo.</summary>
public sealed class ImportacaoZeradosDesatualizadaException(string message) : ImportacaoZeradosException(message);

/// <summary>Uma importação por vez, por aplicação (singleton), como a trava da Steam.</summary>
public sealed class TravaImportacaoZerados
{
    private readonly SemaphoreSlim _semaforo = new(1, 1);

    public Task<bool> TentarEntrarAsync(CancellationToken cancellationToken) =>
        _semaforo.WaitAsync(TimeSpan.Zero, cancellationToken);

    public void Sair() => _semaforo.Release();
}

/// <summary>
/// Importa em lote os jogos zerados de um CSV. A prévia não grava nada; a importação
/// recalcula a prévia, confere se ela é a mesma que a pessoa viu e grava tudo em uma única transação.
/// </summary>
public sealed class ImportacaoZeradosService
{
    public static class Acoes
    {
        public const string Importar = "Importar";
        public const string Unir = "Unir";
        public const string ManterSeparado = "ManterSeparado";
        public const string Ignorar = "Ignorar";
    }

    private readonly GameLifeDbContext _contexto;
    private readonly TravaImportacaoZerados _trava;
    private readonly TimeProvider _relogio;

    public ImportacaoZeradosService(GameLifeDbContext contexto, TravaImportacaoZerados trava, TimeProvider relogio)
    {
        _contexto = contexto;
        _trava = trava;
        _relogio = relogio;
    }

    private DateTime Hoje => _relogio.GetLocalNow().Date;

    public async Task<AnaliseImportacaoZeradosResponse> AnalisarAsync(
        AnalisarImportacaoZeradosRequest request, CancellationToken cancellationToken)
    {
        var biblioteca = await CarregarBibliotecaAsync(cancellationToken);
        return AnalisadorImportacaoZerados.Analisar(request.Conteudo, request.Mapeamento, biblioteca, Hoje).Resposta;
    }

    public async Task<ResultadoImportacaoZeradosResponse> ImportarAsync(
        ImportarZeradosRequest request, CancellationToken cancellationToken)
    {
        if (!await _trava.TentarEntrarAsync(cancellationToken))
            throw new ImportacaoZeradosException("Já existe uma importação em andamento.");

        IDbContextTransaction? transacao = null;
        var confirmada = false;
        try
        {
            if (_contexto.Database.IsRelational())
                transacao = await _contexto.Database.BeginTransactionAsync(cancellationToken);

            var biblioteca = await CarregarBibliotecaAsync(cancellationToken);
            var analise = AnalisadorImportacaoZerados.Analisar(request.Conteudo, request.Mapeamento, biblioteca, Hoje);
            if (analise.ErrosArquivo.Count > 0)
                throw new ImportacaoZeradosException("O arquivo não pode ser importado: " + string.Join(" ", analise.ErrosArquivo));
            if (!string.Equals(analise.Resposta.Assinatura, request.Assinatura, StringComparison.OrdinalIgnoreCase))
            {
                throw new ImportacaoZeradosDesatualizadaException(
                    "A biblioteca ou o arquivo mudou desde a prévia. Gere a prévia de novo e confira as decisões.");
            }

            var plano = Planejar(analise.Linhas, request.Decisoes ?? []);
            var resultado = await AplicarAsync(plano, cancellationToken);

            if (transacao is not null)
            {
                await transacao.CommitAsync(cancellationToken);
                confirmada = true;
            }

            return resultado;
        }
        catch
        {
            // Nada fica pela metade: qualquer falha desfaz a importação inteira.
            if (transacao is not null && !confirmada)
            {
                try
                {
                    await transacao.RollbackAsync(CancellationToken.None);
                }
                catch
                {
                    // A falha original é mais importante.
                }
            }

            _contexto.ChangeTracker.Clear();
            throw;
        }
        finally
        {
            if (transacao is not null) await transacao.DisposeAsync();
            _trava.Sair();
        }
    }

    private sealed record ItemPlano(LinhaAnalisada Linha, string Acao, int? JogoId, bool SubstituirDivergentes);

    private static List<ItemPlano> Planejar(IReadOnlyList<LinhaAnalisada> linhas, IReadOnlyList<DecisaoLinhaZeradoRequest> decisoes)
    {
        var porLinha = new Dictionary<int, DecisaoLinhaZeradoRequest>();
        foreach (var decisao in decisoes)
        {
            if (!porLinha.TryAdd(decisao.Linha, decisao))
                throw new ImportacaoZeradosException($"A linha {decisao.Linha} recebeu mais de uma decisão.");
        }

        var linhasConhecidas = linhas.Select(item => item.Linha).ToHashSet();
        var desconhecidas = porLinha.Keys.Where(linha => !linhasConhecidas.Contains(linha)).Order().ToArray();
        if (desconhecidas.Length > 0)
            throw new ImportacaoZeradosException($"Decisão para linha que não existe no arquivo: {string.Join(", ", desconhecidas)}.");

        var plano = new List<ItemPlano>();
        var semDecisao = new List<int>();
        foreach (var linha in linhas)
        {
            porLinha.TryGetValue(linha.Linha, out var decisao);
            var acao = decisao?.Acao?.Trim();
            switch (linha.Situacao)
            {
                case SituacaoLinhaZerado.Invalido:
                case SituacaoLinhaZerado.Repetido:
                case SituacaoLinhaZerado.JaRegistrado:
                    if (acao is not null && !Igual(acao, Acoes.Ignorar))
                        throw new ImportacaoZeradosException($"A linha {linha.Linha} não pode ser importada ({Descrever(linha.Situacao)}).");
                    plano.Add(new ItemPlano(linha, Acoes.Ignorar, null, false));
                    break;

                case SituacaoLinhaZerado.Novo:
                    if (acao is null || Igual(acao, Acoes.Importar))
                        plano.Add(new ItemPlano(linha, Acoes.Importar, null, false));
                    else if (Igual(acao, Acoes.Ignorar))
                        plano.Add(new ItemPlano(linha, Acoes.Ignorar, null, false));
                    else
                        throw new ImportacaoZeradosException($"A linha {linha.Linha} é um jogo novo: escolha importar ou ignorar.");
                    break;

                case SituacaoLinhaZerado.Correspondencia:
                    if (acao is null)
                    {
                        semDecisao.Add(linha.Linha);
                    }
                    else if (Igual(acao, Acoes.Unir))
                    {
                        if (decisao!.JogoId is not { } jogoId || linha.Candidatos.All(item => item.Jogo.Id != jogoId))
                            throw new ImportacaoZeradosException($"Escolha com qual ficha unir a linha {linha.Linha}.");
                        plano.Add(new ItemPlano(linha, Acoes.Unir, jogoId, decisao.SubstituirDivergentes));
                    }
                    else if (Igual(acao, Acoes.ManterSeparado))
                    {
                        plano.Add(new ItemPlano(linha, Acoes.ManterSeparado, null, false));
                    }
                    else if (Igual(acao, Acoes.Ignorar))
                    {
                        plano.Add(new ItemPlano(linha, Acoes.Ignorar, null, false));
                    }
                    else
                    {
                        throw new ImportacaoZeradosException($"Ação \"{acao}\" desconhecida na linha {linha.Linha}.");
                    }
                    break;
            }
        }

        if (semDecisao.Count > 0)
        {
            throw new ImportacaoZeradosException(
                $"Decida se quer unir, manter separado ou ignorar as linhas: {string.Join(", ", semDecisao)}.");
        }

        // Duas linhas não podem gravar no mesmo jogo e plataforma.
        var destinos = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in plano.Where(item => item.Acao != Acoes.Ignorar))
        {
            var jogo = item.JogoId is { } id ? $"j{id}" : $"n{item.Linha.ChaveTitulo}";
            var destino = $"{jogo}|{item.Linha.ChavePlataforma}";
            if (destinos.TryGetValue(destino, out var outra))
            {
                throw new ImportacaoZeradosException(
                    $"As linhas {outra} e {item.Linha.Linha} gravariam no mesmo jogo e plataforma. Ignore uma delas.");
            }

            destinos[destino] = item.Linha.Linha;
        }

        return plano;
    }

    private async Task<ResultadoImportacaoZeradosResponse> AplicarAsync(List<ItemPlano> plano, CancellationToken cancellationToken)
    {
        var canais = await _contexto.Canais.OrderBy(item => item.Id).ToListAsync(cancellationToken);
        var canaisPorChave = new Dictionary<string, Canal>(StringComparer.Ordinal);
        foreach (var canal in canais)
            canaisPorChave.TryAdd(BaseBiblioteca.ChavePlataforma(canal.Nome), canal);

        var fichasNovas = new Dictionary<string, Jogo>(StringComparer.Ordinal);
        var vinculosSteam = await _contexto.VinculosSteamJogos.Select(item => item.AppId).ToListAsync(cancellationToken);
        var appIdsOcupados = (await _contexto.PendenciasVinculoSteam.Select(item => item.AppId).ToListAsync(cancellationToken))
            .Concat(vinculosSteam).ToHashSet();

        int importados = 0, unidos = 0, separados = 0, ignorados = 0, invalidos = 0, canaisCriados = 0, vinculosCriados = 0;
        var resultados = new List<(int Linha, string Resultado, Jogo? Jogo, string? Motivo)>();

        foreach (var item in plano)
        {
            var linha = item.Linha;
            if (item.Acao == Acoes.Ignorar)
            {
                if (linha.Situacao == SituacaoLinhaZerado.Invalido)
                {
                    invalidos++;
                    resultados.Add((linha.Linha, "Invalido", null, string.Join(" ", linha.Erros)));
                }
                else
                {
                    ignorados++;
                    resultados.Add((linha.Linha, "Ignorado", null, MotivoIgnorado(linha)));
                }

                continue;
            }

            if (!canaisPorChave.TryGetValue(linha.ChavePlataforma, out var canal))
            {
                canal = new Canal { Nome = linha.Plataforma!, PermitePosse = false, PermitePreco = false };
                _contexto.Canais.Add(canal);
                canaisPorChave[linha.ChavePlataforma] = canal;
                canaisCriados++;
            }

            Jogo jogo;
            if (item.Acao == Acoes.Unir)
            {
                jogo = await _contexto.Jogos.SingleAsync(registro => registro.Id == item.JogoId, cancellationToken);
                var acompanhamento = canal.Id == 0
                    ? null
                    : await _contexto.AcompanhamentosJogos.SingleOrDefaultAsync(
                        registro => registro.JogoId == jogo.Id && registro.CanalId == canal.Id, cancellationToken);
                var novo = acompanhamento is null;
                if (acompanhamento is null)
                {
                    var posse = canal.Id == 0
                        ? null
                        : await _contexto.PossesJogos.SingleOrDefaultAsync(
                            registro => registro.JogoId == jogo.Id && registro.CanalId == canal.Id, cancellationToken);
                    acompanhamento = new AcompanhamentoJogo { Jogo = jogo, Canal = canal, PosseJogo = posse };
                    _contexto.AcompanhamentosJogos.Add(acompanhamento);
                }

                UniaoAcompanhamento.Aplicar(acompanhamento, novo, linha.Dados!, item.SubstituirDivergentes);
                unidos++;
                resultados.Add((linha.Linha, "Unido", jogo, null));
            }
            else
            {
                if (!fichasNovas.TryGetValue(linha.ChaveTitulo, out jogo!))
                {
                    jogo = new Jogo { Titulo = linha.Titulo! };
                    _contexto.Jogos.Add(jogo);
                    fichasNovas[linha.ChaveTitulo] = jogo;
                }

                var acompanhamento = new AcompanhamentoJogo { Jogo = jogo, Canal = canal };
                UniaoAcompanhamento.Aplicar(acompanhamento, novo: true, linha.Dados!, substituirDivergentes: false);
                _contexto.AcompanhamentosJogos.Add(acompanhamento);

                if (item.Acao == Acoes.ManterSeparado)
                {
                    separados++;
                    resultados.Add((linha.Linha, "MantidoSeparado", jogo, null));
                }
                else
                {
                    importados++;
                    resultados.Add((linha.Linha, "Importado", jogo, null));
                }
            }

            // Sem vínculo nem pendência para o AppID: a próxima sincronização da Steam já cai nesta ficha.
            if (linha.AppIdSteam is { } appId && appIdsOcupados.Add(appId))
            {
                _contexto.VinculosSteamJogos.Add(new VinculoSteamJogo { AppId = appId, Jogo = jogo });
                vinculosCriados++;
            }
        }

        await _contexto.SaveChangesAsync(cancellationToken);

        return new ResultadoImportacaoZeradosResponse(
            importados,
            unidos,
            separados,
            ignorados,
            invalidos,
            fichasNovas.Count,
            canaisCriados,
            vinculosCriados,
            resultados.Select(item => new ResultadoLinhaZeradoResponse(
                item.Linha, item.Resultado, item.Jogo?.Id, item.Jogo?.Titulo, item.Motivo)).ToArray());
    }

    private async Task<BaseBiblioteca> CarregarBibliotecaAsync(CancellationToken cancellationToken)
    {
        var jogos = await _contexto.Jogos.AsNoTracking()
            .Select(item => new JogoExistente(item.Id, item.Titulo)).ToListAsync(cancellationToken);
        var canais = await _contexto.Canais.AsNoTracking()
            .Select(item => new CanalExistente(item.Id, item.Nome)).ToListAsync(cancellationToken);
        var acompanhamentos = await _contexto.AcompanhamentosJogos.AsNoTracking().ToListAsync(cancellationToken);
        var posses = await _contexto.PossesJogos.AsNoTracking()
            .Select(item => new { item.JogoId, item.CanalId }).ToListAsync(cancellationToken);
        var vinculos = await _contexto.VinculosSteamJogos.AsNoTracking()
            .ToDictionaryAsync(item => item.AppId, item => item.JogoId, cancellationToken);
        var pendencias = await _contexto.PendenciasVinculoSteam.AsNoTracking()
            .Select(item => item.AppId).Distinct().ToListAsync(cancellationToken);

        return new BaseBiblioteca(
            jogos,
            canais,
            acompanhamentos.Select(item => new AcompanhamentoExistente(item.JogoId, item.CanalId, EstadoAcompanhamento.De(item))),
            posses.Select(item => (item.JogoId, item.CanalId)),
            vinculos,
            pendencias.ToHashSet());
    }

    private static string MotivoIgnorado(LinhaAnalisada linha) => linha.Situacao switch
    {
        SituacaoLinhaZerado.Repetido => $"Repetida da linha {linha.RepetidaDaLinha}.",
        SituacaoLinhaZerado.JaRegistrado => "Já estava registrada como zerada.",
        _ => "Ignorada na prévia."
    };

    private static string Descrever(SituacaoLinhaZerado situacao) => situacao switch
    {
        SituacaoLinhaZerado.Invalido => "linha inválida",
        SituacaoLinhaZerado.Repetido => "repetida no arquivo",
        _ => "já registrada"
    };

    private static bool Igual(string acao, string esperada) => string.Equals(acao, esperada, StringComparison.OrdinalIgnoreCase);
}
