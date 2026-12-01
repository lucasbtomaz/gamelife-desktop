using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using gamelife_api.Services.Seguranca;

namespace gamelife_api.Integracoes.Steam;

public sealed partial class SteamWebApiClient : ISteamWebApiClient
{
    public static readonly Uri EnderecoApi = new("https://api.steampowered.com/");
    private static readonly Uri EnderecoLoja = new("https://store.steampowered.com/");

    private readonly HttpClient _http;
    private readonly IArmazenamentoSegredos _segredos;

    public SteamWebApiClient(HttpClient http, IArmazenamentoSegredos segredos)
    {
        _http = http;
        _http.BaseAddress ??= EnderecoApi;
        _segredos = segredos;
    }

    public async Task<IReadOnlyList<JogoSteam>> ObterBibliotecaAsync(string steamId, CancellationToken cancellationToken)
    {
        var chave = await ObterChaveAsync(cancellationToken);
        using var documento = await ObterJsonAsync(
            $"IPlayerService/GetOwnedGames/v1/?key={Uri.EscapeDataString(chave)}&steamid={steamId}" +
            "&include_appinfo=1&include_played_free_games=1&format=json",
            cancellationToken);

        var resposta = documento.RootElement.GetProperty("response");
        if (!resposta.TryGetProperty("game_count", out _))
            throw new SteamPerfilPrivadoException(steamId);
        if (!resposta.TryGetProperty("games", out var jogos))
            return [];

        return jogos.EnumerateArray()
            .Select(jogo => new JogoSteam(
                jogo.GetProperty("appid").GetInt32(),
                jogo.TryGetProperty("name", out var nome) ? nome.GetString() ?? string.Empty : string.Empty,
                jogo.TryGetProperty("playtime_forever", out var minutos) ? minutos.GetInt32() : 0,
                DeUnix(jogo, "rtime_last_played")))
            .ToArray();
    }

    public async Task<ConquistasSteam?> ObterConquistasAsync(string steamId, int appId, CancellationToken cancellationToken)
    {
        var chave = await ObterChaveAsync(cancellationToken);
        using var resposta = await _http.GetAsync(
            $"ISteamUserStats/GetPlayerAchievements/v1/?key={Uri.EscapeDataString(chave)}&steamid={steamId}&appid={appId}",
            cancellationToken);

        if (resposta.StatusCode is HttpStatusCode.Unauthorized)
            throw new SteamChaveInvalidaException();

        // A Steam responde 400 para jogos sem estatísticas e 403 para perfis privados,
        // sempre com um corpo "playerstats". Os dois casos viram "sem conquistas" aqui;
        // a privacidade já é verificada pela biblioteca.
        if (!resposta.IsSuccessStatusCode && resposta.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.Forbidden))
            throw new SteamIntegracaoException($"A Steam respondeu {(int)resposta.StatusCode} ao ler conquistas.");

        await using var corpo = await resposta.Content.ReadAsStreamAsync(cancellationToken);
        using var documento = await JsonDocument.ParseAsync(corpo, cancellationToken: cancellationToken);
        if (!documento.RootElement.TryGetProperty("playerstats", out var estatisticas) ||
            !estatisticas.TryGetProperty("success", out var sucesso) || !sucesso.GetBoolean() ||
            !estatisticas.TryGetProperty("achievements", out var conquistas))
            return null;

        int possiveis = 0, obtidas = 0;
        DateTime? ultima = null;
        foreach (var conquista in conquistas.EnumerateArray())
        {
            possiveis++;
            if (conquista.GetProperty("achieved").GetInt32() != 1) continue;
            obtidas++;
            var data = DeUnix(conquista, "unlocktime");
            if (data > ultima || ultima is null) ultima = data;
        }

        return possiveis == 0 ? null : new ConquistasSteam(obtidas, possiveis, ultima);
    }

    public async Task<IReadOnlyList<int>> ObterListaDesejosAsync(string steamId, CancellationToken cancellationToken)
    {
        using var documento = await ObterJsonAsync(
            $"IWishlistService/GetWishlist/v1/?steamid={steamId}", cancellationToken);
        if (!documento.RootElement.TryGetProperty("response", out var resposta) ||
            !resposta.TryGetProperty("items", out var itens))
            return [];

        return itens.EnumerateArray().Select(item => item.GetProperty("appid").GetInt32()).Distinct().ToArray();
    }

    public async Task<string?> ObterNomeAppAsync(int appId, CancellationToken cancellationToken)
    {
        using var resposta = await _http.GetAsync(
            new Uri(EnderecoLoja, $"api/appdetails?appids={appId}&filters=basic&l=brazilian"), cancellationToken);
        if (!resposta.IsSuccessStatusCode) return null;

        await using var corpo = await resposta.Content.ReadAsStreamAsync(cancellationToken);
        using var documento = await JsonDocument.ParseAsync(corpo, cancellationToken: cancellationToken);
        return documento.RootElement.TryGetProperty(appId.ToString(), out var app) &&
               app.TryGetProperty("success", out var sucesso) && sucesso.GetBoolean() &&
               app.TryGetProperty("data", out var dados) && dados.TryGetProperty("name", out var nome)
            ? nome.GetString()
            : null;
    }

    public async Task<string> ResolverSteamIdAsync(string entrada, CancellationToken cancellationToken)
    {
        var texto = entrada.Trim().TrimEnd('/');
        if (SteamId64().IsMatch(texto)) return texto;

        var perfil = PerfilPorId().Match(texto);
        if (perfil.Success) return perfil.Groups[1].Value;

        var personalizado = PerfilPersonalizado().Match(texto);
        var apelido = personalizado.Success ? personalizado.Groups[1].Value : texto;
        if (!ApelidoValido().IsMatch(apelido))
            throw new SteamContaNaoEncontradaException(entrada);

        var chave = await ObterChaveAsync(cancellationToken);
        using var documento = await ObterJsonAsync(
            $"ISteamUser/ResolveVanityURL/v1/?key={Uri.EscapeDataString(chave)}&vanityurl={Uri.EscapeDataString(apelido)}",
            cancellationToken);
        var resposta = documento.RootElement.GetProperty("response");
        if (resposta.TryGetProperty("success", out var sucesso) && sucesso.GetInt32() == 1 &&
            resposta.TryGetProperty("steamid", out var steamId))
            return steamId.GetString()!;

        throw new SteamContaNaoEncontradaException(entrada);
    }

    public async Task<string?> ObterNomePerfilAsync(string steamId, CancellationToken cancellationToken)
    {
        var chave = await ObterChaveAsync(cancellationToken);
        using var documento = await ObterJsonAsync(
            $"ISteamUser/GetPlayerSummaries/v2/?key={Uri.EscapeDataString(chave)}&steamids={steamId}", cancellationToken);
        var jogadores = documento.RootElement.GetProperty("response").GetProperty("players");
        return jogadores.GetArrayLength() == 0 ? null : jogadores[0].GetProperty("personaname").GetString();
    }

    private async Task<string> ObterChaveAsync(CancellationToken cancellationToken)
    {
        var chave = await _segredos.ObterAsync(NomesSegredos.ChaveSteamWebApi, cancellationToken);
        return string.IsNullOrWhiteSpace(chave) ? throw new SteamChaveAusenteException() : chave;
    }

    private async Task<JsonDocument> ObterJsonAsync(string caminho, CancellationToken cancellationToken)
    {
        HttpResponseMessage resposta;
        try
        {
            resposta = await _http.GetAsync(caminho, cancellationToken);
        }
        catch (HttpRequestException)
        {
            // A mensagem original pode conter a URL; não repassamos para não vazar a chave.
            throw new SteamIntegracaoException("Não foi possível conectar à Steam. Verifique a internet.", null);
        }

        using (resposta)
        {
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new SteamChaveInvalidaException();
            if (resposta.StatusCode is HttpStatusCode.TooManyRequests)
                throw new SteamIntegracaoException("A Steam limitou as requisições. Tente de novo em alguns minutos.");
            if (!resposta.IsSuccessStatusCode)
                throw new SteamIntegracaoException($"A Steam respondeu {(int)resposta.StatusCode}.");

            await using var corpo = await resposta.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonDocument.ParseAsync(corpo, cancellationToken: cancellationToken);
        }
    }

    private static DateTime? DeUnix(JsonElement elemento, string propriedade) =>
        elemento.TryGetProperty(propriedade, out var valor) && valor.GetInt64() > 0
            ? DateTimeOffset.FromUnixTimeSeconds(valor.GetInt64()).UtcDateTime
            : null;

    [GeneratedRegex(@"^\d{17}$")]
    private static partial Regex SteamId64();

    [GeneratedRegex(@"steamcommunity\.com/profiles/(\d{17})", RegexOptions.IgnoreCase)]
    private static partial Regex PerfilPorId();

    [GeneratedRegex(@"steamcommunity\.com/id/([^/?#]+)", RegexOptions.IgnoreCase)]
    private static partial Regex PerfilPersonalizado();

    [GeneratedRegex(@"^[A-Za-z0-9_-]{2,32}$")]
    private static partial Regex ApelidoValido();
}
