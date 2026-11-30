using System.Net;
using System.Net.Http.Json;
using gamelife_api.Contracts;
using gamelife_api.Integracoes.Steam;
using gamelife_api.Tests.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace gamelife_api.Tests.Steam;

public sealed class SteamEndpointsTests : IDisposable
{
    private const string Chave = "0123456789abcdef0123456789abcdef";
    private readonly SteamClienteFalso _steam = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public SteamEndpointsTests()
    {
        _factory = new GameLifeApiFactory().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ISteamWebApiClient>();
                services.AddSingleton<ISteamWebApiClient>(_steam);
            }));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task ChaveNuncaVoltaNaConfiguracao()
    {
        var salvar = await _client.PutAsJsonAsync("/api/steam/chave", new { chave = Chave });
        Assert.Equal(HttpStatusCode.NoContent, salvar.StatusCode);

        var corpo = await _client.GetStringAsync("/api/steam/configuracao");

        Assert.Contains("\"chaveConfigurada\":true", corpo);
        Assert.DoesNotContain(Chave, corpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ChaveComFormatoInvalidoEhRecusada()
    {
        var resposta = await _client.PutAsJsonAsync("/api/steam/chave", new { chave = "nao-e-uma-chave-da-steam" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task ContaDuplicadaDevolve409()
    {
        var primeira = await _client.PostAsJsonAsync("/api/steam/contas", new { perfil = "76561198000000001", apelido = "Principal" });
        var segunda = await _client.PostAsJsonAsync("/api/steam/contas", new { perfil = "76561198000000001" });

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
    }

    [Fact]
    public async Task ApelidoPadraoVemDoPerfilSteam()
    {
        var resposta = await _client.PostAsJsonAsync("/api/steam/contas", new { perfil = "76561198000000042" });

        var conta = await resposta.Content.ReadFromJsonAsync<ContaSteamResponse>();
        Assert.Equal("Perfil 42", conta!.Apelido);
    }

    [Fact]
    public async Task SincronizarSemContaExplicaOQueFalta()
    {
        var resposta = await _client.PostAsync("/api/steam/sincronizar", null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("conta Steam", problema!.Detail);
    }

    [Fact]
    public async Task SincronizaEMostraDetalhePorContaNaFicha()
    {
        _steam.Biblioteca("76561198000000001", new JogoSteam(620, "Portal 2", 90, DateTime.UtcNow.AddDays(-2)));
        _steam.Biblioteca("76561198000000002", new JogoSteam(620, "Portal 2", 30, DateTime.UtcNow.AddDays(-1)));
        await _client.PostAsJsonAsync("/api/steam/contas", new { perfil = "76561198000000001", apelido = "Principal" });
        await _client.PostAsJsonAsync("/api/steam/contas", new { perfil = "76561198000000002", apelido = "Secundária" });

        var sincronizacao = await _client.PostAsync("/api/steam/sincronizar", null);
        sincronizacao.EnsureSuccessStatusCode();
        var biblioteca = await _client.GetFromJsonAsync<List<JogoBibliotecaResponse>>("/biblioteca");

        var jogo = Assert.Single(biblioteca!);
        var detalhe = await _client.GetFromJsonAsync<SteamJogoResponse>($"/api/steam/jogos/{jogo.JogoId}");
        Assert.Equal(2m, detalhe!.TempoTotalHoras);
        Assert.Equal(["Principal", "Secundária"], detalhe.Contas.Select(conta => conta.Apelido));
        Assert.Equal(2m, Assert.Single(jogo.Plataformas).Acompanhamento!.TempoEmHoras);
    }

    [Fact]
    public async Task PendenciaPodeVirarFichaNova()
    {
        await _client.PostAsJsonAsync("/biblioteca", new
        {
            titulo = "Dark Souls III",
            plataformas = new[] { new { plataforma = "PlayStation", midiaFisica = true } }
        });
        _steam.Biblioteca("76561198000000001", new JogoSteam(374320, "DARK SOULS™ III: Deluxe Edition", 60, DateTime.UtcNow));
        await _client.PostAsJsonAsync("/api/steam/contas", new { perfil = "76561198000000001" });
        await _client.PostAsync("/api/steam/sincronizar", null);

        var pendencia = Assert.Single((await _client.GetFromJsonAsync<List<PendenciaSteamResponse>>("/api/steam/pendencias"))!);
        Assert.Equal("Dark Souls III", pendencia.JogoSugeridoTitulo);

        var criar = await _client.PostAsync($"/api/steam/pendencias/{pendencia.Id}/criar-jogo", null);
        criar.EnsureSuccessStatusCode();
        var repetir = await _client.PostAsync($"/api/steam/pendencias/{pendencia.Id}/ignorar", null);

        Assert.Empty((await _client.GetFromJsonAsync<List<PendenciaSteamResponse>>("/api/steam/pendencias"))!);
        Assert.Equal(HttpStatusCode.NotFound, repetir.StatusCode);
        Assert.Equal(2, (await _client.GetFromJsonAsync<List<JogoBibliotecaResponse>>("/biblioteca"))!.Count);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
