using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Models.Steam;

public sealed class ContaSteam
{
    public int Id { get; set; }

    [Required, MaxLength(17)]
    public string SteamId { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Apelido { get; set; } = string.Empty;

    public DateTime? UltimaSincronizacao { get; set; }

    public ICollection<DadosContaSteamJogo> Jogos { get; set; } = [];
}
