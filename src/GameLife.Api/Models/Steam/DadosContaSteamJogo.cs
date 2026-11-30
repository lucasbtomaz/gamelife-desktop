using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Models.Steam;

/// <summary>Dados de um AppID em uma conta específica, como a Steam informou.</summary>
public sealed class DadosContaSteamJogo
{
    public int Id { get; set; }
    public int ContaSteamId { get; set; }
    public int AppId { get; set; }

    [MaxLength(200)]
    public string? NomeSteam { get; set; }

    public int MinutosJogados { get; set; }
    public DateTime? UltimaVezJogado { get; set; }

    /// <summary>Quando as conquistas foram lidas. Só relemos se o jogo foi aberto depois disso.</summary>
    public DateTime? ConquistasLidasEm { get; set; }

    /// <summary>Nulo quando ainda não foi lido ou quando o jogo não tem conquistas.</summary>
    public int? ConquistasObtidas { get; set; }
    public int? ConquistasPossiveis { get; set; }
    public DateTime? CemPorCentoEm { get; set; }
    public DateTime AtualizadoEm { get; set; }

    public ContaSteam ContaSteam { get; set; } = null!;
}
