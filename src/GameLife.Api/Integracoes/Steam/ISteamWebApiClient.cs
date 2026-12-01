namespace gamelife_api.Integracoes.Steam;

/// <summary>
/// Fronteira com a Steam. Só busca e converte dados; nunca grava no banco.
/// </summary>
public interface ISteamWebApiClient
{
    Task<IReadOnlyList<JogoSteam>> ObterBibliotecaAsync(string steamId, CancellationToken cancellationToken);

    /// <summary>Devolve null quando o jogo não tem conquistas.</summary>
    Task<ConquistasSteam?> ObterConquistasAsync(string steamId, int appId, CancellationToken cancellationToken);

    Task<IReadOnlyList<int>> ObterListaDesejosAsync(string steamId, CancellationToken cancellationToken);

    Task<string?> ObterNomeAppAsync(int appId, CancellationToken cancellationToken);

    /// <summary>Aceita SteamID64, URL /profiles/... ou URL /id/... e devolve o SteamID64.</summary>
    Task<string> ResolverSteamIdAsync(string entrada, CancellationToken cancellationToken);

    Task<string?> ObterNomePerfilAsync(string steamId, CancellationToken cancellationToken);
}
