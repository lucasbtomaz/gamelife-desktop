using System.Net;
using gamelife_api.Integracoes.Steam;
using gamelife_api.Services.Seguranca;

namespace gamelife_api.Tests.Steam;

public sealed class SteamWebApiClientTests
{
    private const string Chave = "0123456789ABCDEF0123456789ABCDEF";
    private const string SteamId = "76561198000000001";

    private static async Task<(SteamWebApiClient Cliente, SteamHttpFalso Http)> CriarAsync(bool comChave = true)
    {
        var segredos = new ArmazenamentoSegredosEmMemoria();
        if (comChave) await segredos.SalvarAsync(NomesSegredos.ChaveSteamWebApi, Chave, CancellationToken.None);
        var http = new SteamHttpFalso();
        return (new SteamWebApiClient(new HttpClient(http), segredos), http);
    }

    [Fact]
    public async Task BibliotecaConverteMinutosEUltimaVez()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetOwnedGames", """
            {"response":{"game_count":2,"games":[
              {"appid":620,"name":"Portal 2","playtime_forever":125,"rtime_last_played":1700000000},
              {"appid":400,"name":"Portal","playtime_forever":0,"rtime_last_played":0}]}}
            """);

        var jogos = await cliente.ObterBibliotecaAsync(SteamId, CancellationToken.None);

        Assert.Equal(2, jogos.Count);
        Assert.Equal(new JogoSteam(620, "Portal 2", 125, DateTimeOffset.FromUnixTimeSeconds(1700000000).UtcDateTime), jogos[0]);
        Assert.Null(jogos[1].UltimaVezJogado);
        Assert.Contains("include_appinfo=1", http.Requisicoes.Single().Query);
    }

    [Fact]
    public async Task BibliotecaSemGameCountIndicaPerfilPrivado()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetOwnedGames", """{"response":{}}""");

        var erro = await Assert.ThrowsAsync<SteamPerfilPrivadoException>(
            () => cliente.ObterBibliotecaAsync(SteamId, CancellationToken.None));

        Assert.Contains("públicos", erro.Message);
    }

    [Fact]
    public async Task BibliotecaVaziaDeVerdadeNaoEhErro()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetOwnedGames", """{"response":{"game_count":0}}""");

        Assert.Empty(await cliente.ObterBibliotecaAsync(SteamId, CancellationToken.None));
    }

    [Fact]
    public async Task ConquistasContamObtidasPossiveisEUltimoDesbloqueio()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetPlayerAchievements", """
            {"playerstats":{"success":true,"achievements":[
              {"apiname":"A","achieved":1,"unlocktime":1600000000},
              {"apiname":"B","achieved":1,"unlocktime":1650000000},
              {"apiname":"C","achieved":0,"unlocktime":0}]}}
            """);

        var conquistas = await cliente.ObterConquistasAsync(SteamId, 620, CancellationToken.None);

        Assert.NotNull(conquistas);
        Assert.Equal(2, conquistas.Obtidas);
        Assert.Equal(3, conquistas.Possiveis);
        Assert.False(conquistas.Completo);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1650000000).UtcDateTime, conquistas.UltimoDesbloqueio);
    }

    [Fact]
    public async Task JogoSemEstatisticasDevolveNulo()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetPlayerAchievements",
            """{"playerstats":{"error":"Requested app has no stats","success":false}}""",
            HttpStatusCode.BadRequest);

        Assert.Null(await cliente.ObterConquistasAsync(SteamId, 400, CancellationToken.None));
    }

    [Fact]
    public async Task ListaDesejosDevolveAppIdsSemRepetir()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetWishlist", """
            {"response":{"items":[{"appid":10,"priority":1},{"appid":20,"priority":2},{"appid":10,"priority":3}]}}
            """);

        Assert.Equal([10, 20], await cliente.ObterListaDesejosAsync(SteamId, CancellationToken.None));
    }

    [Fact]
    public async Task ListaDesejosPrivadaOuVaziaDevolveVazio()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetWishlist", """{"response":{}}""");

        Assert.Empty(await cliente.ObterListaDesejosAsync(SteamId, CancellationToken.None));
    }

    [Fact]
    public async Task NomeDoAppVemDaLoja()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("appdetails", """{"1145360":{"success":true,"data":{"name":"Hades"}}}""");

        Assert.Equal("Hades", await cliente.ObterNomeAppAsync(1145360, CancellationToken.None));
        Assert.Equal("store.steampowered.com", http.Requisicoes.Single().Host);
    }

    [Theory]
    [InlineData("76561198000000001")]
    [InlineData("https://steamcommunity.com/profiles/76561198000000001/")]
    public async Task ResolveSteamIdSemConsultarAApi(string entrada)
    {
        var (cliente, http) = await CriarAsync(comChave: false);

        Assert.Equal(SteamId, await cliente.ResolverSteamIdAsync(entrada, CancellationToken.None));
        Assert.Empty(http.Requisicoes);
    }

    [Fact]
    public async Task ResolveUrlPersonalizadaPelaApi()
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("ResolveVanityURL", """{"response":{"steamid":"76561198000000001","success":1}}""");

        var steamId = await cliente.ResolverSteamIdAsync("https://steamcommunity.com/id/bento_gamer", CancellationToken.None);

        Assert.Equal(SteamId, steamId);
        Assert.Contains("vanityurl=bento_gamer", http.Requisicoes.Single().Query);
    }

    [Fact]
    public async Task SemChaveAvisaAntesDeChamarASteam()
    {
        var (cliente, http) = await CriarAsync(comChave: false);

        await Assert.ThrowsAsync<SteamChaveAusenteException>(
            () => cliente.ObterBibliotecaAsync(SteamId, CancellationToken.None));
        Assert.Empty(http.Requisicoes);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ErrosNuncaExpoemAChave(HttpStatusCode status)
    {
        var (cliente, http) = await CriarAsync();
        http.Responder("GetOwnedGames", "{}", status);

        var erro = await Assert.ThrowsAnyAsync<SteamIntegracaoException>(
            () => cliente.ObterBibliotecaAsync(SteamId, CancellationToken.None));

        Assert.DoesNotContain(Chave, erro.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
