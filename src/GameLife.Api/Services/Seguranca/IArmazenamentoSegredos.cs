namespace gamelife_api.Services.Seguranca;

/// <summary>
/// Guarda segredos locais (como a chave da Steam Web API) fora do banco e do Git.
/// A API depende só desta abstração; o Desktop registra a implementação com DPAPI.
/// </summary>
public interface IArmazenamentoSegredos
{
    Task<string?> ObterAsync(string nome, CancellationToken cancellationToken);
    Task SalvarAsync(string nome, string valor, CancellationToken cancellationToken);
    Task RemoverAsync(string nome, CancellationToken cancellationToken);
}

public static class NomesSegredos
{
    public const string ChaveSteamWebApi = "steam-api";
}
