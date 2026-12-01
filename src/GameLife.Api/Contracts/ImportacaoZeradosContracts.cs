using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Contracts;

/// <summary>Índice (a partir de 0) da coluna do CSV usada em cada campo. Nulo = não usar.</summary>
public sealed record MapeamentoZeradosRequest(
    int? Titulo,
    int? Plataforma,
    int? DataZerado,
    int? AnoZerado,
    int? Horas,
    int? ConquistasObtidas,
    int? ConquistasPossiveis,
    int? Identificador);

public sealed record AnalisarImportacaoZeradosRequest(
    [Required] string Conteudo,
    MapeamentoZeradosRequest? Mapeamento);

public sealed record AnaliseImportacaoZeradosResponse(
    string Delimitador,
    IReadOnlyList<string> Colunas,
    MapeamentoZeradosRequest Mapeamento,
    IReadOnlyList<string> ErrosArquivo,
    IReadOnlyList<LinhaImportacaoZeradoResponse> Linhas,
    ContagemAnaliseZeradosResponse Contagem,
    string Assinatura);

public sealed record ContagemAnaliseZeradosResponse(
    int Total,
    int Novos,
    int ParaDecidir,
    int JaRegistrados,
    int Repetidos,
    int Invalidos);

/// <summary>
/// Situação: Novo, Correspondencia, JaRegistrado, Repetido ou Invalido.
/// AcaoSugerida só vem preenchida quando a correspondência não é ambígua.
/// </summary>
public sealed record LinhaImportacaoZeradoResponse(
    int Linha,
    string Situacao,
    string? Titulo,
    string? Plataforma,
    bool PlataformaNova,
    DateTime? DataZerado,
    string? PrecisaoData,
    decimal? Horas,
    int? ConquistasObtidas,
    int? ConquistasPossiveis,
    string? Identificador,
    IReadOnlyList<string> Erros,
    IReadOnlyList<string> Avisos,
    int? RepetidaDaLinha,
    int? MesmaFichaNovaDaLinha,
    int? JaRegistradoNoJogoId,
    bool Ambigua,
    string? AcaoSugerida,
    int? JogoSugeridoId,
    IReadOnlyList<CandidatoZeradoResponse> Candidatos);

/// <summary>Motivo: Identificador, TituloExato ou TituloParecido.</summary>
public sealed record CandidatoZeradoResponse(
    int JogoId,
    string Titulo,
    string Motivo,
    IReadOnlyList<string> Plataformas,
    AcompanhamentoExistenteZeradoResponse? AcompanhamentoNaPlataforma,
    IReadOnlyList<DiferencaCampoZeradoResponse> Alteracoes,
    IReadOnlyList<DiferencaCampoZeradoResponse> Conflitos);

public sealed record AcompanhamentoExistenteZeradoResponse(
    string Status,
    DateTime? DataStatus,
    decimal? TempoEmHoras,
    int? ConquistasObtidas,
    int? ConquistasPossiveis);

public sealed record DiferencaCampoZeradoResponse(string Campo, string? Atual, string? Arquivo);

/// <summary>Acao: Importar, Unir, ManterSeparado ou Ignorar.</summary>
public sealed record DecisaoLinhaZeradoRequest(
    int Linha,
    [Required] string Acao,
    int? JogoId,
    bool SubstituirDivergentes);

public sealed record ImportarZeradosRequest(
    [Required] string Conteudo,
    MapeamentoZeradosRequest? Mapeamento,
    [Required] string Assinatura,
    IReadOnlyList<DecisaoLinhaZeradoRequest>? Decisoes);

public sealed record ResultadoImportacaoZeradosResponse(
    int Importados,
    int Unidos,
    int MantidosSeparados,
    int Ignorados,
    int Invalidos,
    int FichasCriadas,
    int PlataformasCriadas,
    int VinculosSteamCriados,
    IReadOnlyList<ResultadoLinhaZeradoResponse> Linhas);

/// <summary>Resultado: Importado, Unido, MantidoSeparado, Ignorado ou Invalido.</summary>
public sealed record ResultadoLinhaZeradoResponse(int Linha, string Resultado, int? JogoId, string? Titulo, string? Motivo);
