namespace gamelife_api.Integracoes.Steam;

/// <summary>Um jogo da biblioteca de uma conta, como a Steam devolve.</summary>
public sealed record JogoSteam(int AppId, string Nome, int MinutosJogados, DateTime? UltimaVezJogado);

/// <summary>Resumo das conquistas de um jogo em uma conta.</summary>
public sealed record ConquistasSteam(int Obtidas, int Possiveis, DateTime? UltimoDesbloqueio)
{
    public bool Completo => Possiveis > 0 && Obtidas == Possiveis;
}

public class SteamIntegracaoException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class SteamChaveAusenteException()
    : SteamIntegracaoException("Cadastre a chave da Steam Web API antes de sincronizar.");

public sealed class SteamChaveInvalidaException()
    : SteamIntegracaoException("A Steam recusou a chave da Web API. Gere uma nova chave e cadastre de novo.");

public sealed class SteamPerfilPrivadoException(string steamId)
    : SteamIntegracaoException(
        $"A conta {steamId} não expõe a biblioteca. Deixe o perfil e os \"Detalhes de jogo\" como públicos na Steam.");

public sealed class SteamContaNaoEncontradaException(string entrada)
    : SteamIntegracaoException($"Não foi possível encontrar uma conta Steam para \"{entrada}\".");
