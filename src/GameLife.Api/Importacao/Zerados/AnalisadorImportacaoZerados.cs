using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using gamelife_api.Contracts;
using gamelife_api.Integracoes.Steam;
using gamelife_api.Services;

namespace gamelife_api.Importacao.Zerados;

public sealed record JogoExistente(int Id, string Titulo);

public sealed record CanalExistente(int Id, string Nome);

public sealed record AcompanhamentoExistente(int JogoId, int CanalId, EstadoAcompanhamento Estado);

/// <summary>Fotografia da biblioteca usada na análise. Não toca no banco.</summary>
public sealed class BaseBiblioteca
{
    private readonly Dictionary<string, List<JogoExistente>> _porTituloExato = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<JogoExistente>> _porTituloSolto = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CanalExistente> _canaisPorChave = new(StringComparer.Ordinal);
    private readonly Dictionary<(int JogoId, int CanalId), EstadoAcompanhamento> _acompanhamentos = [];
    private readonly Dictionary<int, SortedSet<string>> _plataformasPorJogo = [];
    private readonly Dictionary<int, JogoExistente> _jogos = [];

    public BaseBiblioteca(
        IEnumerable<JogoExistente> jogos,
        IEnumerable<CanalExistente> canais,
        IEnumerable<AcompanhamentoExistente> acompanhamentos,
        IEnumerable<(int JogoId, int CanalId)> posses,
        IReadOnlyDictionary<int, int> vinculosSteam,
        IReadOnlySet<int> appIdsComPendenciaSteam)
    {
        VinculosSteam = vinculosSteam;
        AppIdsComPendenciaSteam = appIdsComPendenciaSteam;

        foreach (var jogo in jogos.OrderBy(item => item.Id))
        {
            _jogos[jogo.Id] = jogo;
            Indexar(_porTituloExato, BibliotecaService.NormalizarTitulo(jogo.Titulo), jogo);
            Indexar(_porTituloSolto, ResolvedorJogoSteam.ChaveSolta(jogo.Titulo), jogo);
        }

        var canaisPorId = new Dictionary<int, CanalExistente>();
        foreach (var canal in canais.OrderBy(item => item.Id))
        {
            canaisPorId[canal.Id] = canal;
            _canaisPorChave.TryAdd(ChavePlataforma(canal.Nome), canal);
        }

        foreach (var item in acompanhamentos)
        {
            _acompanhamentos[(item.JogoId, item.CanalId)] = item.Estado;
            AdicionarPlataforma(item.JogoId, item.CanalId, canaisPorId);
        }

        foreach (var (jogoId, canalId) in posses)
            AdicionarPlataforma(jogoId, canalId, canaisPorId);
    }

    public IReadOnlyDictionary<int, int> VinculosSteam { get; }
    public IReadOnlySet<int> AppIdsComPendenciaSteam { get; }

    public static string ChavePlataforma(string nome) => BibliotecaService.NormalizarTitulo(nome);

    public CanalExistente? Canal(string chavePlataforma) => _canaisPorChave.GetValueOrDefault(chavePlataforma);

    public JogoExistente? Jogo(int id) => _jogos.GetValueOrDefault(id);

    public IReadOnlyList<JogoExistente> PorTituloExato(string chave) =>
        chave.Length > 0 && _porTituloExato.TryGetValue(chave, out var lista) ? lista : [];

    public IReadOnlyList<JogoExistente> PorTituloSolto(string chave) =>
        chave.Length > 0 && _porTituloSolto.TryGetValue(chave, out var lista) ? lista : [];

    public EstadoAcompanhamento? Acompanhamento(int jogoId, int? canalId) =>
        canalId is { } id ? _acompanhamentos.GetValueOrDefault((jogoId, id)) : null;

    public IReadOnlyList<string> Plataformas(int jogoId) =>
        _plataformasPorJogo.TryGetValue(jogoId, out var nomes) ? [.. nomes] : [];

    private static void Indexar(Dictionary<string, List<JogoExistente>> indice, string chave, JogoExistente jogo)
    {
        if (chave.Length == 0) return;
        if (!indice.TryGetValue(chave, out var lista)) indice[chave] = lista = [];
        lista.Add(jogo);
    }

    private void AdicionarPlataforma(int jogoId, int canalId, Dictionary<int, CanalExistente> canais)
    {
        if (!canais.TryGetValue(canalId, out var canal)) return;
        if (!_plataformasPorJogo.TryGetValue(jogoId, out var nomes))
            _plataformasPorJogo[jogoId] = nomes = new SortedSet<string>(StringComparer.Ordinal);
        nomes.Add(canal.Nome);
    }
}

public enum SituacaoLinhaZerado
{
    Novo,
    Correspondencia,
    JaRegistrado,
    Repetido,
    Invalido
}

public enum MotivoCandidato
{
    Identificador,
    TituloExato,
    TituloParecido
}

public sealed record CandidatoAnalisado(
    JogoExistente Jogo,
    MotivoCandidato Motivo,
    IReadOnlyList<string> Plataformas,
    EstadoAcompanhamento? Atual,
    IReadOnlyList<MudancaCampo> Mudancas)
{
    /// <summary>O arquivo não traz nada que já não esteja gravado como zerado nesta plataforma.</summary>
    public bool JaRegistrado => Atual?.Status == Models.StatusAcompanhamentoJogo.Zerado && Mudancas.All(item => item.Conflito);
}

public sealed class LinhaAnalisada
{
    public required int Linha { get; init; }
    public SituacaoLinhaZerado Situacao { get; set; }
    public string? Titulo { get; set; }
    public string? Plataforma { get; set; }
    public string ChaveTitulo { get; set; } = string.Empty;
    public string ChavePlataforma { get; set; } = string.Empty;
    public CanalExistente? Canal { get; set; }
    public DadosZerado? Dados { get; set; }
    public string? Identificador { get; set; }
    public int? AppIdSteam { get; set; }
    public List<string> Erros { get; } = [];
    public List<string> Avisos { get; } = [];

    /// <summary>Avisos sobre como a linha será gravada; só aparecem se ela puder ser gravada.</summary>
    public List<string> AvisosDeGravacao { get; } = [];
    public int? RepetidaDaLinha { get; set; }
    public int? MesmaFichaNovaDaLinha { get; set; }
    public int? JaRegistradoNoJogoId { get; set; }
    public List<CandidatoAnalisado> Candidatos { get; } = [];
    public bool Ambigua { get; set; }
}

public sealed record ResultadoAnaliseZerados(
    IReadOnlyList<LinhaAnalisada> Linhas,
    IReadOnlyList<string> ErrosArquivo,
    AnaliseImportacaoZeradosResponse Resposta);

/// <summary>
/// Monta a prévia da importação: valida cada linha, encontra repetidas no arquivo e
/// procura correspondências na biblioteca. Lógica pura, sem gravar nada.
/// </summary>
public static class AnalisadorImportacaoZerados
{
    public const int TamanhoMaximoTitulo = 200;
    public const int TamanhoMaximoPlataforma = 100;
    public const int TamanhoMaximoIdentificador = 50;
    private const string ChaveSteam = "STEAM";

    public static ResultadoAnaliseZerados Analisar(
        string? conteudo,
        MapeamentoZeradosRequest? mapeamentoInformado,
        BaseBiblioteca biblioteca,
        DateTime hoje)
    {
        TabelaCsv tabela;
        try
        {
            tabela = LeitorCsv.Ler(conteudo);
        }
        catch (ArquivoCsvInvalidoException excecao)
        {
            var vazio = new MapeamentoZeradosRequest(null, null, null, null, null, null, null, null);
            return Montar(";", [], mapeamentoInformado ?? vazio, [excecao.Message], []);
        }

        var mapeamento = mapeamentoInformado ?? MapeamentoColunasZerados.Sugerir(tabela.Cabecalho);
        var delimitador = tabela.Delimitador == '\t' ? "\\t" : tabela.Delimitador.ToString();
        var errosMapeamento = MapeamentoColunasZerados.Validar(mapeamento, tabela.Cabecalho.Count);
        if (errosMapeamento.Count > 0)
            return Montar(delimitador, tabela.Cabecalho, mapeamento, errosMapeamento, []);

        var linhas = tabela.Linhas.Select(linha => Interpretar(linha, mapeamento, biblioteca, hoje)).ToList();
        MarcarRepetidas(linhas);
        foreach (var linha in linhas.Where(item => item.Erros.Count == 0 && item.RepetidaDaLinha is null))
            ProcurarCorrespondencias(linha, biblioteca);
        AgruparFichasNovas(linhas);

        return Montar(delimitador, tabela.Cabecalho, mapeamento, [], linhas);
    }

    private static LinhaAnalisada Interpretar(
        LinhaCsv linhaCsv, MapeamentoZeradosRequest mapeamento, BaseBiblioteca biblioteca, DateTime hoje)
    {
        string Celula(int? indice) =>
            indice is { } valor && valor < linhaCsv.Campos.Count ? linhaCsv.Campos[valor].Trim() : string.Empty;

        var linha = new LinhaAnalisada { Linha = linhaCsv.Numero };
        var titulo = Celula(mapeamento.Titulo);
        var plataforma = Celula(mapeamento.Plataforma);
        linha.Titulo = titulo.Length == 0 ? null : titulo;
        linha.Plataforma = plataforma.Length == 0 ? null : plataforma;

        if (titulo.Length == 0)
            linha.Erros.Add("Título vazio.");
        else if (titulo.Length > TamanhoMaximoTitulo)
            linha.Erros.Add($"Título com mais de {TamanhoMaximoTitulo} caracteres.");
        else if (BibliotecaService.NormalizarTitulo(titulo).Length == 0)
            linha.Erros.Add("Título sem letras ou números.");

        if (plataforma.Length == 0)
            linha.Erros.Add("Plataforma vazia.");
        else if (plataforma.Length > TamanhoMaximoPlataforma)
            linha.Erros.Add($"Plataforma com mais de {TamanhoMaximoPlataforma} caracteres.");
        else if (BaseBiblioteca.ChavePlataforma(plataforma).Length == 0)
            linha.Erros.Add("Plataforma sem letras ou números.");

        linha.ChaveTitulo = BibliotecaService.NormalizarTitulo(titulo);
        linha.ChavePlataforma = BaseBiblioteca.ChavePlataforma(plataforma);
        linha.Canal = biblioteca.Canal(linha.ChavePlataforma);

        DataZerado? data = null;
        var textoData = Celula(mapeamento.DataZerado);
        var textoAno = Celula(mapeamento.AnoZerado);
        string? erroData = null;
        if (ValoresZerado.TentarLerData(textoData, hoje, out var lidaData, out erroData))
            data = lidaData;
        else if (erroData is null && ValoresZerado.TentarLerData(textoAno, hoje, out var lidaAno, out erroData))
            data = lidaAno;

        if (erroData is not null)
            linha.Erros.Add(erroData);
        else if (data is null)
            linha.Erros.Add("Informe a data ou o ano em que o jogo foi zerado.");

        if (!ValoresZerado.TentarLerHoras(Celula(mapeamento.Horas), out var horas, out var erroHoras))
            linha.Erros.Add(erroHoras!);

        if (!ValoresZerado.TentarLerConquistas(
                Celula(mapeamento.ConquistasObtidas), Celula(mapeamento.ConquistasPossiveis),
                out var obtidas, out var possiveis, out var erroConquistas, out var avisoConquistas))
            linha.Erros.Add(erroConquistas!);
        if (avisoConquistas is not null)
            linha.Avisos.Add(avisoConquistas);

        var identificador = Celula(mapeamento.Identificador);
        if (identificador.Length > 0)
        {
            linha.Identificador = identificador;
            if (identificador.Length > TamanhoMaximoIdentificador)
                linha.Erros.Add($"Identificador com mais de {TamanhoMaximoIdentificador} caracteres.");
            else if (linha.ChavePlataforma == ChaveSteam)
            {
                if (int.TryParse(identificador, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out var appId) && appId > 0)
                    linha.AppIdSteam = appId;
                else
                    linha.Erros.Add($"AppID da Steam \"{identificador}\" inválido: use só números.");
            }
        }

        if (linha.Erros.Count == 0)
        {
            linha.Dados = new DadosZerado(data!.Value, horas, obtidas, possiveis);
            if (linha.Canal is null)
                linha.AvisosDeGravacao.Add($"A plataforma \"{plataforma}\" ainda não existe no GameLife e será criada.");
            if (data.Value.Precisao == PrecisaoData.Ano)
                linha.AvisosDeGravacao.Add($"Só o ano foi informado: será gravado como 01/01/{data.Value.Data.Year}.");
            else if (data.Value.Precisao == PrecisaoData.Mes)
                linha.AvisosDeGravacao.Add($"Só mês e ano foram informados: será gravado como 01/{data.Value}.");
        }

        linha.Situacao = linha.Erros.Count > 0 ? SituacaoLinhaZerado.Invalido : SituacaoLinhaZerado.Novo;
        return linha;
    }

    /// <summary>Repetida = mesmo título normalizado na mesma plataforma, ou o mesmo AppID da Steam.</summary>
    private static void MarcarRepetidas(List<LinhaAnalisada> linhas)
    {
        var vistas = new Dictionary<string, LinhaAnalisada>(StringComparer.Ordinal);
        foreach (var linha in linhas.Where(item => item.Situacao != SituacaoLinhaZerado.Invalido))
        {
            var chaves = new List<string> { $"t|{linha.ChaveTitulo}|{linha.ChavePlataforma}" };
            if (linha.AppIdSteam is { } appId) chaves.Add($"steam|{appId}");

            var primeira = chaves.Select(chave => vistas.GetValueOrDefault(chave)).FirstOrDefault(item => item is not null);
            if (primeira is not null)
            {
                linha.Situacao = SituacaoLinhaZerado.Repetido;
                linha.RepetidaDaLinha = primeira.Linha;
                if (primeira.Dados != linha.Dados)
                    linha.Avisos.Add($"Os dados diferem da linha {primeira.Linha}; vale a primeira ocorrência.");
                continue;
            }

            foreach (var chave in chaves) vistas[chave] = linha;
        }
    }

    private static void ProcurarCorrespondencias(LinhaAnalisada linha, BaseBiblioteca biblioteca)
    {
        IReadOnlyList<(JogoExistente Jogo, MotivoCandidato Motivo)> encontrados;
        if (linha.AppIdSteam is { } appId && biblioteca.VinculosSteam.TryGetValue(appId, out var jogoVinculado) &&
            biblioteca.Jogo(jogoVinculado) is { } jogoDoAppId)
        {
            encontrados = [(jogoDoAppId, MotivoCandidato.Identificador)];
        }
        else
        {
            var exatos = biblioteca.PorTituloExato(linha.ChaveTitulo);
            encontrados = exatos.Count > 0
                ? exatos.Select(jogo => (jogo, MotivoCandidato.TituloExato)).ToArray()
                : biblioteca.PorTituloSolto(ResolvedorJogoSteam.ChaveSolta(linha.Titulo))
                    .Select(jogo => (jogo, MotivoCandidato.TituloParecido)).ToArray();
        }

        foreach (var (jogo, motivo) in encontrados)
        {
            var atual = biblioteca.Acompanhamento(jogo.Id, linha.Canal?.Id);
            linha.Candidatos.Add(new CandidatoAnalisado(
                jogo, motivo, biblioteca.Plataformas(jogo.Id), atual,
                UniaoAcompanhamento.Planejar(atual, linha.Dados!)));
        }

        var registrado = linha.Candidatos.FirstOrDefault(item => item.JaRegistrado);
        if (registrado is not null)
        {
            linha.Situacao = SituacaoLinhaZerado.JaRegistrado;
            linha.JaRegistradoNoJogoId = registrado.Jogo.Id;
            var conflitos = registrado.Mudancas.Where(item => item.Conflito).ToArray();
            if (conflitos.Length > 0)
            {
                linha.Avisos.Add("Valores diferentes mantidos na biblioteca: " +
                                 string.Join("; ", conflitos.Select(item => $"{item.Rotulo} {item.Atual} (arquivo: {item.Arquivo})")) + ".");
            }
            return;
        }

        if (linha.Candidatos.Count == 0) return;

        linha.Situacao = SituacaoLinhaZerado.Correspondencia;
        linha.Ambigua = linha.Candidatos.Count > 1 || linha.Candidatos[0].Motivo == MotivoCandidato.TituloParecido;
    }

    /// <summary>Linhas novas com o mesmo título (em plataformas diferentes) viram uma única ficha.</summary>
    private static void AgruparFichasNovas(List<LinhaAnalisada> linhas)
    {
        var primeiras = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var linha in linhas.Where(item => item.Situacao == SituacaoLinhaZerado.Novo))
        {
            if (primeiras.TryGetValue(linha.ChaveTitulo, out var primeira))
                linha.MesmaFichaNovaDaLinha = primeira;
            else
                primeiras[linha.ChaveTitulo] = linha.Linha;
        }
    }

    private static ResultadoAnaliseZerados Montar(
        string delimitador,
        IReadOnlyList<string> colunas,
        MapeamentoZeradosRequest mapeamento,
        IReadOnlyList<string> errosArquivo,
        IReadOnlyList<LinhaAnalisada> linhas)
    {
        var respostas = linhas.Select(Projetar).ToArray();
        var contagem = new ContagemAnaliseZeradosResponse(
            linhas.Count,
            linhas.Count(item => item.Situacao == SituacaoLinhaZerado.Novo),
            linhas.Count(item => item.Situacao == SituacaoLinhaZerado.Correspondencia),
            linhas.Count(item => item.Situacao == SituacaoLinhaZerado.JaRegistrado),
            linhas.Count(item => item.Situacao == SituacaoLinhaZerado.Repetido),
            linhas.Count(item => item.Situacao == SituacaoLinhaZerado.Invalido));

        var assinatura = CalcularAssinatura(delimitador, colunas, mapeamento, errosArquivo, respostas);
        return new ResultadoAnaliseZerados(
            linhas,
            errosArquivo,
            new AnaliseImportacaoZeradosResponse(delimitador, colunas, mapeamento, errosArquivo, respostas, contagem, assinatura));
    }

    private static LinhaImportacaoZeradoResponse Projetar(LinhaAnalisada linha)
    {
        var sugerido = linha.Situacao == SituacaoLinhaZerado.Correspondencia && !linha.Ambigua
            ? linha.Candidatos[0].Jogo.Id
            : (int?)null;
        var acaoSugerida = linha.Situacao switch
        {
            SituacaoLinhaZerado.Novo => "Importar",
            SituacaoLinhaZerado.Correspondencia => sugerido.HasValue ? "Unir" : null,
            _ => "Ignorar"
        };

        return new LinhaImportacaoZeradoResponse(
            linha.Linha,
            linha.Situacao.ToString(),
            linha.Titulo,
            linha.Plataforma,
            linha.Canal is null,
            linha.Dados?.Data.Data,
            linha.Dados?.Data.Precisao.ToString(),
            linha.Dados?.Horas,
            linha.Dados?.ConquistasObtidas,
            linha.Dados?.ConquistasPossiveis,
            linha.Identificador,
            linha.Erros,
            linha.Situacao is SituacaoLinhaZerado.Novo or SituacaoLinhaZerado.Correspondencia
                ? [.. linha.Avisos, .. linha.AvisosDeGravacao]
                : linha.Avisos,
            linha.RepetidaDaLinha,
            linha.MesmaFichaNovaDaLinha,
            linha.JaRegistradoNoJogoId,
            linha.Ambigua,
            acaoSugerida,
            sugerido,
            linha.Candidatos.Select(candidato => new CandidatoZeradoResponse(
                candidato.Jogo.Id,
                candidato.Jogo.Titulo,
                candidato.Motivo.ToString(),
                candidato.Plataformas,
                candidato.Atual is null
                    ? null
                    : new AcompanhamentoExistenteZeradoResponse(
                        candidato.Atual.Status.ToString(),
                        candidato.Atual.DataStatus,
                        candidato.Atual.TempoEmHoras,
                        candidato.Atual.ConquistasObtidas,
                        candidato.Atual.ConquistasPossiveis),
                candidato.Mudancas.Where(item => !item.Conflito)
                    .Select(item => new DiferencaCampoZeradoResponse(item.Rotulo, item.Atual, item.Arquivo)).ToArray(),
                candidato.Mudancas.Where(item => item.Conflito)
                    .Select(item => new DiferencaCampoZeradoResponse(item.Rotulo, item.Atual, item.Arquivo)).ToArray()))
                .ToArray());
    }

    /// <summary>
    /// Resumo da prévia. A importação recalcula a análise e recusa a gravação se a assinatura mudou,
    /// o que impede gravar decisões tomadas sobre uma biblioteca que já não é a mesma.
    /// </summary>
    private static string CalcularAssinatura(
        string delimitador,
        IReadOnlyList<string> colunas,
        MapeamentoZeradosRequest mapeamento,
        IReadOnlyList<string> errosArquivo,
        IReadOnlyList<LinhaImportacaoZeradoResponse> linhas)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new { delimitador, colunas, mapeamento, errosArquivo, linhas });
        return Convert.ToHexString(SHA256.HashData(json));
    }
}
