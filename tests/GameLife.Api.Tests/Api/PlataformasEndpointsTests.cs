using System.Net;
using System.Net.Http.Json;
using gamelife_api.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace gamelife_api.Tests.Api;

public sealed class PlataformasEndpointsTests : IClassFixture<GameLifeApiFactory>
{
    private readonly GameLifeApiFactory _factory;
    private readonly HttpClient _client;

    public PlataformasEndpointsTests(GameLifeApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CatalogoAgrupaLojasEDispositivosPorEcossistema()
    {
        var catalogo = await _client.GetFromJsonAsync<CatalogoResponse>("/api/plataformas/catalogo");

        Assert.Contains(catalogo!.Ecossistemas, item => item.Codigo == "PlayStation" && item.Nome == "PlayStation");
        Assert.Contains(catalogo.Dispositivos, item => item.Codigo == "ps5" && item.Nome == "PlayStation 5" && item.Ecossistema == "PlayStation");
        Assert.Contains(catalogo.Lojas, item => item.Codigo == "steam" && item.PermiteConta);
        Assert.Contains(catalogo.Lojas, item => item.Codigo == "nuuvem" && !item.PermiteConta && item.PermitePreco);
    }

    [Fact]
    public async Task MarcaEDesmarcaDispositivosQuePossuo()
    {
        await _client.PutAsJsonAsync("/api/plataformas/meus-dispositivos/ps2", new { possuo = true });
        var marcado = await _client.PutAsJsonAsync("/api/plataformas/meus-dispositivos/xbox-360", new { possuo = true });
        Assert.Equal(HttpStatusCode.OK, marcado.StatusCode);
        await _client.PutAsJsonAsync("/api/plataformas/meus-dispositivos/xbox-360", new { possuo = true });

        var meus = await _client.GetFromJsonAsync<string[]>("/api/plataformas/meus-dispositivos");
        Assert.Contains("ps2", meus!);
        Assert.Single(meus!, item => item == "xbox-360");

        await _client.PutAsJsonAsync("/api/plataformas/meus-dispositivos/ps2", new { possuo = false });
        meus = await _client.GetFromJsonAsync<string[]>("/api/plataformas/meus-dispositivos");
        Assert.DoesNotContain("ps2", meus!);
    }

    [Fact]
    public async Task RejeitaDispositivoForaDoCatalogo()
    {
        var resposta = await _client.PutAsJsonAsync("/api/plataformas/meus-dispositivos/atari-9000", new { possuo = true });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task CadastraRenomeiaEExcluiContasPorLoja()
    {
        var pessoal = await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = "epic", apelido = "Pessoal" });
        var secundaria = await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = "epic", apelido = "Secundária" });
        Assert.Equal(HttpStatusCode.Created, pessoal.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secundaria.StatusCode);
        var conta = await secundaria.Content.ReadFromJsonAsync<ContaResponse>();
        Assert.Equal("Epic Games Store", conta!.LojaNome);

        var renomeada = await _client.PutAsJsonAsync($"/api/plataformas/contas/{conta.Id}", new { apelido = "Trabalho" });
        Assert.Equal(HttpStatusCode.OK, renomeada.StatusCode);
        var contas = await _client.GetFromJsonAsync<ContaResponse[]>("/api/plataformas/contas");
        Assert.Contains(contas!, item => item.LojaCodigo == "epic" && item.Apelido == "Trabalho");

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/plataformas/contas/{conta.Id}")).StatusCode);
        contas = await _client.GetFromJsonAsync<ContaResponse[]>("/api/plataformas/contas");
        Assert.DoesNotContain(contas!, item => item.Id == conta.Id);
    }

    [Fact]
    public async Task ImpedeContaDuplicadaNaMesmaLoja()
    {
        await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = "gog", apelido = "Pessoal" });

        var duplicada = await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = "gog", apelido = "  pessoal " });

        Assert.Equal(HttpStatusCode.Conflict, duplicada.StatusCode);
    }

    [Theory]
    [InlineData("loja-inexistente", "Pessoal")]
    [InlineData("nuuvem", "Pessoal")]
    [InlineData("steam", "")]
    [InlineData("steam", "jogador@exemplo.com")]
    public async Task RejeitaContaInvalidaOuComEmail(string loja, string apelido)
    {
        var resposta = await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = loja, apelido });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task PreviaSugereDestinoSemAlterarNenhumRegistro()
    {
        var sufixo = Guid.NewGuid().ToString("N")[..6];
        foreach (var codigo in new[] { "ps4", "ps5", "xbox-series-s" })
            await _client.PutAsJsonAsync($"/api/plataformas/meus-dispositivos/{codigo}", new { possuo = true });
        foreach (var apelido in new[] { "Pessoal", "Secundária" })
            await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = "playstation-store", apelido });
        var steam = await (await _client.PostAsJsonAsync("/api/plataformas/contas", new { lojaCodigo = "steam", apelido = "Pessoal" }))
            .Content.ReadFromJsonAsync<ContaResponse>();

        (await _client.PostAsJsonAsync("/biblioteca", new
        {
            titulo = $"Digital PSN {sufixo}",
            plataformas = new[] { new { plataforma = "PSN", midiaFisica = false } }
        })).EnsureSuccessStatusCode();
        (await _client.PostAsJsonAsync("/biblioteca", new
        {
            titulo = $"Disco PS4 {sufixo}",
            plataformas = new[] { new { plataforma = "PlayStation 4", midiaFisica = true, compraDigital = false } }
        })).EnsureSuccessStatusCode();
        await Acompanhar($"Jogado na Steam {sufixo}", "STEAM");
        await Acompanhar($"Jogado na PSN {sufixo}", "PSN");
        await Acompanhar($"Jogado no Series {sufixo}", "Xbox Series X|S");
        var antes = await ContarAsync();

        var previa = await _client.GetFromJsonAsync<PreviaResponse[]>("/api/plataformas/conversao/previa");

        Assert.Equal(antes, await ContarAsync());
        var psn = Assert.Single(previa!, item => item.Canal == "PSN");
        Assert.Equal("Loja", psn.Classificacao);
        var possePsn = Assert.Single(psn.Destinos, item => item.Uso == "PosseDigital");
        Assert.Equal("playstation-store", possePsn.LojaCodigo);
        Assert.True(possePsn.DecisaoNecessaria);
        Assert.Equal(2, possePsn.OpcoesConta.Length);
        var jogadoPsn = Assert.Single(psn.Destinos, item => item.Uso == "Acompanhamento");
        Assert.True(jogadoPsn.DecisaoNecessaria);
        Assert.Equal(["ps4", "ps5"], jogadoPsn.OpcoesDispositivo);

        var ps4 = Assert.Single(previa!, item => item.Canal == "PlayStation 4");
        var disco = Assert.Single(ps4.Destinos, item => item.Uso == "MidiaFisica");
        Assert.Equal("ps4", disco.DispositivoCodigo);
        Assert.False(disco.DecisaoNecessaria);

        var steamCanal = Assert.Single(previa!, item => item.Canal == "STEAM");
        var jogadoSteam = Assert.Single(steamCanal.Destinos, item => item.Uso == "Acompanhamento");
        Assert.Equal("pc", jogadoSteam.DispositivoCodigo);
        Assert.False(jogadoSteam.DecisaoNecessaria);

        var series = Assert.Single(previa!, item => item.Canal == "Xbox Series X|S");
        var jogadoSeries = Assert.Single(series.Destinos, item => item.Uso == "Acompanhamento");
        Assert.Equal("xbox-series-s", jogadoSeries.DispositivoCodigo);
        Assert.False(jogadoSeries.DecisaoNecessaria);
        Assert.NotNull(steam);
    }

    private async Task Acompanhar(string titulo, string plataforma)
    {
        (await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", new
        {
            titulo,
            plataforma,
            status = "Zerado",
            adicionarBiblioteca = false
        })).EnsureSuccessStatusCode();
    }

    private async Task<(int Canais, int Posses, int Acompanhamentos)> ContarAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<GameLifeDbContext>();
        return (await contexto.Canais.CountAsync(), await contexto.PossesJogos.CountAsync(), await contexto.AcompanhamentosJogos.CountAsync());
    }

    private sealed record CatalogoResponse(ItemCatalogo[] Ecossistemas, LojaResponse[] Lojas, DispositivoResponse[] Dispositivos);
    private sealed record ItemCatalogo(string Codigo, string Nome);
    private sealed record LojaResponse(string Codigo, string Nome, string? Ecossistema, bool PermiteConta, bool PermitePreco);
    private sealed record DispositivoResponse(string Codigo, string Nome, string Ecossistema);
    private sealed record ContaResponse(int Id, string LojaCodigo, string LojaNome, string Apelido);
    private sealed record PreviaResponse(int CanalId, string Canal, string Classificacao, DestinoResponse[] Destinos);
    private sealed record DestinoResponse(
        string Uso, int Quantidade, string? LojaCodigo, int? ContaId, string? DispositivoCodigo,
        int[] OpcoesConta, string[] OpcoesDispositivo, bool DecisaoNecessaria, string? Motivo);
}
