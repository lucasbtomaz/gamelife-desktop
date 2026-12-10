namespace gamelife_api.Contracts;

/// <summary>
/// Um acompanhamento visto pela retrospectiva: os dados informados pelo usuário
/// somados ao que a Steam trouxe na última sincronização.
/// </summary>
public sealed record ItemRetrospectivaResponse(
    int Id,
    int JogoId,
    string Titulo,
    string Plataforma,
    string Status,
    DateTime? IniciadoEm,
    DateTime? DataStatus,
    decimal? TempoEmHoras,
    int? ConquistasObtidas,
    int? ConquistasPossiveis,
    int? Avaliacao,
    int? AnoLancamento,
    int? AppIdSteam,
    DateTime? UltimaVezJogadoSteam,
    DateTime? CemPorCentoEm,
    bool SincronizadoSteam);
