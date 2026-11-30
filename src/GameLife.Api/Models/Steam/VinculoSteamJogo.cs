namespace gamelife_api.Models.Steam;

/// <summary>
/// Liga um AppID da Steam a uma ficha de jogo. É a chave contra duplicação:
/// um AppID aponta para um único jogo, mas um jogo pode ter vários AppIDs
/// (edições diferentes em contas diferentes).
/// </summary>
public sealed class VinculoSteamJogo
{
    public int Id { get; set; }
    public int AppId { get; set; }
    public int JogoId { get; set; }
    public Jogo Jogo { get; set; } = null!;
}
