using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Models;

// Os valores são gravados como inteiros no banco. Novos estados entram sempre no fim,
// com número explícito, para não alterar o significado dos registros existentes.
public enum StatusAcompanhamentoJogo
{
    NaoTerminado = 0,
    Zerado = 1,
    Dropado = 2,
    Pausado = 3,
    Completo100 = 4,
    NaoIniciado = 5
}

public sealed class AcompanhamentoJogo
{
    public int Id { get; set; }

    [Range(1, int.MaxValue)]
    public int JogoId { get; set; }

    [Range(1, int.MaxValue)]
    public int CanalId { get; set; }

    public int? PosseJogoId { get; set; }
    public StatusAcompanhamentoJogo Status { get; set; }
    public DateTime? DataStatus { get; set; }

    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    public decimal? TempoEmHoras { get; set; }

    [Range(0, int.MaxValue)]
    public int? ConquistasPossiveis { get; set; }

    [Range(0, int.MaxValue)]
    public int? ConquistasObtidas { get; set; }

    public DateTime? IniciadoEm { get; set; }

    [Range(1, 10, ErrorMessage = "A avaliação deve ficar entre 1 e 10.")]
    public int? Avaliacao { get; set; }

    public Jogo Jogo { get; set; } = null!;
    public Canal Canal { get; set; } = null!;
    public PosseJogo? PosseJogo { get; set; }
}
