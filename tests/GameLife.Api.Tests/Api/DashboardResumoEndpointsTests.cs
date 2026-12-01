using System.Net.Http.Json;
using gamelife_api.Context;
using gamelife_api.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Tests.Api;

public sealed class DashboardResumoEndpointsTests : IClassFixture<GameLifeApiFactory>
{
    private readonly HttpClient _client;
    private readonly GameLifeApiFactory _factory;

    public DashboardResumoEndpointsTests(GameLifeApiFactory factory)
    {
        _factory = factory;
        using var scope = factory.Services.CreateScope();
        var contexto = scope.ServiceProvider.GetRequiredService<GameLifeDbContext>();
        contexto.Database.EnsureDeleted();
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task RefleteBibliotecaFinalizacoesHorasConquistasPlataformasEAnos()
    {
        var hades = await AdicionarJogo("Hades", "STEAM", "PC");
        var steam = hades.Plataformas.Single(item => item.Nome == "STEAM");
        var playstation = await AdicionarJogo("Astro Bot", "PlayStation 5");
        var playstationPosse = playstation.Plataformas.Single();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var contexto = scope.ServiceProvider.GetRequiredService<GameLifeDbContext>();
            contexto.AcompanhamentosJogos.AddRange(
                new AcompanhamentoJogo
                {
                    JogoId = hades.JogoId,
                    CanalId = steam.CanalId,
                    PosseJogoId = steam.PosseId,
                    Status = StatusAcompanhamentoJogo.Zerado,
                    DataStatus = new DateTime(2024, 6, 15, 20, 30, 0, DateTimeKind.Utc),
                    TempoEmHoras = 31.5m,
                    ConquistasPossiveis = 100,
                    ConquistasObtidas = 69
                },
                new AcompanhamentoJogo
                {
                    JogoId = playstation.JogoId,
                    CanalId = playstationPosse.CanalId,
                    PosseJogoId = playstationPosse.PosseId,
                    Status = StatusAcompanhamentoJogo.NaoTerminado,
                    TempoEmHoras = 120m
                });
            await contexto.SaveChangesAsync();
        }

        var dashboard = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard/inicio");

        Assert.NotNull(dashboard);
        Assert.Equal(new DateTime(2020, 9, 29), dashboard.Perfil.DataEntrada.Date);
        Assert.Equal(2, dashboard.Resumo.TotalJogos);
        Assert.Equal(1, dashboard.Resumo.JogosZerados);
        Assert.Equal(31.5m, dashboard.Resumo.HorasZeradas);
        Assert.Equal(100, dashboard.Resumo.ConquistasPossiveis);
        Assert.Equal(69, dashboard.Resumo.ConquistasObtidas);
        Assert.Equal(69.00m, dashboard.Resumo.PercentualConquistas);
        Assert.Equal(1, TotalDa(dashboard.BibliotecaPorPlataforma, "STEAM"));
        Assert.Equal(1, TotalDa(dashboard.BibliotecaPorPlataforma, "PC"));
        Assert.Equal(1, TotalDa(dashboard.BibliotecaPorPlataforma, "PSN"));
        Assert.Equal(0, TotalDa(dashboard.BibliotecaPorPlataforma, "AMAZON PRIME"));
        Assert.Equal(1, TotalDa(dashboard.ZeradosPorPlataforma, "STEAM"));
        Assert.Equal(0, TotalDa(dashboard.ZeradosPorPlataforma, "PSN"));
        Assert.Equal(1, dashboard.ZeradosPorAno.Single(item => item.Ano == 2024).Total);
        Assert.Equal(0, dashboard.ZeradosPorAno.Single(item => item.Ano == 2043).Total);
        Assert.Equal(2020, dashboard.ZeradosPorAno.First().Ano);
        Assert.Equal(0, dashboard.ZeradosPorAno.Single(item => item.Ano == 2020).Total);
    }

    [Fact]
    public async Task ExibeAlertaNaTelaInicialParaJogoNaBibliotecaComPrecoMonitoradoEPermiteSilenciar()
    {
        var titulo = $"Alerta Desejo {Guid.NewGuid()}";
        var desejoResp = await _client.PostAsJsonAsync("/api/lista-desejos", new { titulo, precoDesejado = 80m });
        desejoResp.EnsureSuccessStatusCode();
        var desejo = await desejoResp.Content.ReadFromJsonAsync<DesejoSimples>();

        await _client.PostAsJsonAsync($"/api/lista-desejos/{desejo!.Id}/precos", new
        {
            nomeCanal = "NUUVEM",
            precoAtual = 75m,
            disponivel = true
        });
        await _client.PostAsJsonAsync($"/api/lista-desejos/{desejo.Id}/precos", new
        {
            nomeCanal = "STEAM",
            precoAtual = 90m,
            disponivel = true
        });

        await AdicionarJogo(titulo, "PC");

        var inicioComAlerta = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard/inicio");
        var alerta = Assert.Single(inicioComAlerta!.AlertasListaDesejos, item => item.DesejoId == desejo.Id);
        Assert.Equal(titulo, alerta.Titulo);
        Assert.Equal(["NUUVEM", "STEAM"], alerta.LojasMonitoradas);

        var silenciar = await _client.PostAsync($"/api/lista-desejos/{desejo.Id}/continuar-monitorando", content: null);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, silenciar.StatusCode);

        var inicioSemAlerta = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard/inicio");
        Assert.DoesNotContain(inicioSemAlerta!.AlertasListaDesejos, item => item.DesejoId == desejo.Id);

        var desejos = await _client.GetFromJsonAsync<DesejoSimples[]>("/api/lista-desejos");
        Assert.Contains(desejos!, item => item.Id == desejo.Id);
    }

    private async Task<JogoBibliotecaResponse> AdicionarJogo(string titulo, params string[] plataformas)
    {
        var response = await _client.PostAsJsonAsync("/biblioteca", new
        {
            titulo,
            plataformas = plataformas.Select(plataforma => new { plataforma, midiaFisica = false })
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JogoBibliotecaResponse>())!;
    }

    private static int TotalDa(IEnumerable<DistribuicaoResponse> itens, string nome)
        => itens.Single(item => item.Plataforma == nome).Total;

    private sealed record JogoBibliotecaResponse(int JogoId, PlataformaBibliotecaResponse[] Plataformas);
    private sealed record PlataformaBibliotecaResponse(int PosseId, int CanalId, string Nome);
    private sealed record PerfilResponse(DateTime DataEntrada);
    private sealed record ResumoResponse(
        int TotalJogos,
        int JogosZerados,
        decimal HorasZeradas,
        int ConquistasPossiveis,
        int ConquistasObtidas,
        decimal PercentualConquistas);
    private sealed record DistribuicaoResponse(string Plataforma, int Total);
    private sealed record ZeradosAnoResponse(int Ano, int Total);
    private sealed record DesejoSimples(int Id, int JogoId);

    private sealed record AlertaDesejoResponse(
        int DesejoId,
        int JogoId,
        string Titulo,
        string[] LojasMonitoradas,
        decimal? MenorPrecoAtual);

    private sealed record DashboardResponse(
        PerfilResponse Perfil,
        ResumoResponse Resumo,
        DistribuicaoResponse[] BibliotecaPorPlataforma,
        DistribuicaoResponse[] ZeradosPorPlataforma,
        ZeradosAnoResponse[] ZeradosPorAno,
        AlertaDesejoResponse[] AlertasListaDesejos);
}
