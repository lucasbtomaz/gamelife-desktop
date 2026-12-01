using gamelife_api.Models;

namespace gamelife_api.Services;

public static class ProgressoJogo
{
    public const int AvaliacaoMinima = 1;
    public const int AvaliacaoMaxima = 10;

    // Ordem usada para resumir um jogo acompanhado em várias plataformas.
    private static readonly StatusAcompanhamentoJogo[] Precedencia =
    [
        StatusAcompanhamentoJogo.Completo100,
        StatusAcompanhamentoJogo.Zerado,
        StatusAcompanhamentoJogo.Dropado,
        StatusAcompanhamentoJogo.NaoTerminado,
        StatusAcompanhamentoJogo.Pausado,
        StatusAcompanhamentoJogo.NaoIniciado
    ];

    public static bool EhConcluido(StatusAcompanhamentoJogo status) =>
        status is StatusAcompanhamentoJogo.Zerado or StatusAcompanhamentoJogo.Completo100;

    public static bool EhEncerrado(StatusAcompanhamentoJogo status) =>
        EhConcluido(status) || status == StatusAcompanhamentoJogo.Dropado;

    public static StatusAcompanhamentoJogo EstadoPredominante(IReadOnlySet<StatusAcompanhamentoJogo> estados) =>
        Precedencia.FirstOrDefault(estados.Contains, StatusAcompanhamentoJogo.NaoTerminado);

    public static string? ValidarInicioEAvaliacao(DateTime? iniciadoEm, DateTime? dataStatus, int? avaliacao)
    {
        if (avaliacao is < AvaliacaoMinima or > AvaliacaoMaxima)
            return $"A avaliação deve ficar entre {AvaliacaoMinima} e {AvaliacaoMaxima}.";
        if (iniciadoEm.HasValue && dataStatus.HasValue && iniciadoEm.Value.Date > dataStatus.Value.Date)
            return "A data de início não pode ser posterior à data do status.";
        return null;
    }
}
