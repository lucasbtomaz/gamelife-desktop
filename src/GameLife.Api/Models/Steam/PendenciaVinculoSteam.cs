using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Models.Steam;

public enum OrigemPendenciaSteam
{
    Biblioteca,
    ListaDesejos
}

public enum SituacaoPendenciaSteam
{
    Pendente,
    Resolvida,
    Ignorada
}

public sealed class PendenciaVinculoSteam
{
    public int Id { get; set; }
    public int AppId { get; set; }

    [Required, MaxLength(200)]
    public string NomeSteam { get; set; } = string.Empty;

    public OrigemPendenciaSteam Origem { get; set; }
    public int? JogoSugeridoId { get; set; }
    public Jogo? JogoSugerido { get; set; }
    public SituacaoPendenciaSteam Situacao { get; set; } = SituacaoPendenciaSteam.Pendente;
    public DateTime CriadaEm { get; set; }
}
