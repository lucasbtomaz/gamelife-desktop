using System.Net;
using System.Net.Http.Json;

namespace gamelife_api.Tests.Api;

public sealed class EstadosProgressoEndpointsTests : IClassFixture<GameLifeApiFactory>
{
    private readonly HttpClient _client;

    public EstadosProgressoEndpointsTests(GameLifeApiFactory factory) => _client = factory.CreateClient();

    [Theory]
    [InlineData("NaoIniciado")]
    [InlineData("NaoTerminado")]
    [InlineData("Pausado")]
    [InlineData("Dropado")]
    [InlineData("Zerado")]
    [InlineData("Completo100")]
    public async Task AceitaTodosOsEstadosDeProgresso(string status)
    {
        var resposta = await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo($"Estado {status} {Guid.NewGuid()}", status));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<AcompanhamentoResponse>();
        Assert.Equal(status, criado!.Status);
    }

    [Fact]
    public async Task RegistraDataDeInicioEAvaliacaoEDevolveNaListagem()
    {
        var titulo = $"Avaliado {Guid.NewGuid()}";
        var resposta = await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo(
            titulo, "Pausado", iniciadoEm: new DateTime(2026, 1, 10), dataStatus: new DateTime(2026, 2, 1), avaliacao: 8));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var lista = await _client.GetFromJsonAsync<List<AcompanhamentoResponse>>("/api/acompanhamentos-jogos");
        var item = Assert.Single(lista!, registro => registro.Titulo == titulo);
        Assert.Equal("Pausado", item.Status);
        Assert.Equal(new DateTime(2026, 1, 10), item.IniciadoEm);
        Assert.Equal(8, item.Avaliacao);
    }

    [Fact]
    public async Task ContratoAntigoSemInicioNemAvaliacaoContinuaFuncionando()
    {
        var resposta = await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", new
        {
            titulo = $"Contrato antigo {Guid.NewGuid()}",
            plataforma = "PC",
            status = "Zerado",
            adicionarBiblioteca = false
        });

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await resposta.Content.ReadFromJsonAsync<AcompanhamentoResponse>();
        Assert.Null(criado!.IniciadoEm);
        Assert.Null(criado.Avaliacao);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task RejeitaAvaliacaoForaDaEscala(int avaliacao)
    {
        var resposta = await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo($"Nota {Guid.NewGuid()}", "Zerado", avaliacao: avaliacao));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task RejeitaInicioDepoisDaDataDoStatus()
    {
        var resposta = await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo(
            $"Datas {Guid.NewGuid()}", "Zerado", iniciadoEm: new DateTime(2026, 5, 2), dataStatus: new DateTime(2026, 5, 1)));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task ResumoContaCompleto100ComoZeradoEDetalhaOsNovosEstados()
    {
        var anterior = await _client.GetFromJsonAsync<ResumoResponse>("/api/acompanhamentos-jogos/resumo");
        await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo($"Platinado {Guid.NewGuid()}", "Completo100"));
        await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo($"Pausado {Guid.NewGuid()}", "Pausado"));
        await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo($"Backlog {Guid.NewGuid()}", "NaoIniciado"));

        var resumo = await _client.GetFromJsonAsync<ResumoResponse>("/api/acompanhamentos-jogos/resumo");

        Assert.Equal(anterior!.Total + 3, resumo!.Total);
        Assert.Equal(anterior.Zerados + 1, resumo.Zerados);
        Assert.Equal(anterior.Completos100 + 1, resumo.Completos100);
        Assert.Equal(anterior.Pausados + 1, resumo.Pausados);
        Assert.Equal(anterior.NaoIniciados + 1, resumo.NaoIniciados);
        Assert.Equal(anterior.NaoTerminados + 2, resumo.NaoTerminados);
        Assert.Equal(anterior.Dropados, resumo.Dropados);
    }

    [Fact]
    public async Task BibliotecaSalvaEDevolveNovosEstadosComInicioEAvaliacao()
    {
        var titulo = $"Ficha {Guid.NewGuid()}";
        var resposta = await _client.PostAsJsonAsync("/biblioteca", new
        {
            titulo,
            plataformas = new[]
            {
                new
                {
                    plataforma = "STEAM",
                    midiaFisica = false,
                    acompanhamento = new { status = "Completo100", iniciadoEm = (DateTime?)new DateTime(2025, 3, 1), dataStatus = (DateTime?)new DateTime(2025, 6, 1), avaliacao = (int?)10 }
                },
                new
                {
                    plataforma = "PlayStation 5",
                    midiaFisica = false,
                    acompanhamento = new { status = "Pausado", iniciadoEm = (DateTime?)null, dataStatus = (DateTime?)null, avaliacao = (int?)null }
                }
            }
        });

        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        var biblioteca = await _client.GetFromJsonAsync<List<JogoBibliotecaResponse>>("/biblioteca");
        var jogo = Assert.Single(biblioteca!, item => item.Titulo == titulo);
        var steam = Assert.Single(jogo.Plataformas, item => item.Nome == "STEAM");
        Assert.Equal("Completo100", steam.Acompanhamento!.Status);
        Assert.Equal(new DateTime(2025, 3, 1), steam.Acompanhamento.IniciadoEm);
        Assert.Equal(10, steam.Acompanhamento.Avaliacao);
        var ps5 = Assert.Single(jogo.Plataformas, item => item.Nome == "PlayStation 5");
        Assert.Equal("Pausado", ps5.Acompanhamento!.Status);
    }

    [Fact]
    public async Task BibliotecaRejeitaAvaliacaoForaDaEscala()
    {
        var resposta = await _client.PostAsJsonAsync("/biblioteca", new
        {
            titulo = $"Ficha inválida {Guid.NewGuid()}",
            plataformas = new[]
            {
                new { plataforma = "PC", midiaFisica = false, acompanhamento = new { status = "Zerado", avaliacao = 42 } }
            }
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task InicioContaCompleto100ComoJogoZerado()
    {
        var anterior = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard/inicio");
        await _client.PostAsJsonAsync("/api/acompanhamentos-jogos", Novo(
            $"Cem por cento {Guid.NewGuid()}", "Completo100", dataStatus: new DateTime(2026, 4, 1), tempoEmHoras: 12m));

        var atual = await _client.GetFromJsonAsync<DashboardResponse>("/api/dashboard/inicio");

        Assert.Equal(anterior!.Resumo.JogosZerados + 1, atual!.Resumo.JogosZerados);
        Assert.Equal(anterior.Resumo.HorasZeradas + 12m, atual.Resumo.HorasZeradas);
    }

    private static object Novo(
        string titulo,
        string status,
        DateTime? iniciadoEm = null,
        DateTime? dataStatus = null,
        int? avaliacao = null,
        decimal? tempoEmHoras = null) => new
    {
        titulo,
        plataforma = "PC",
        status,
        dataStatus,
        tempoEmHoras,
        conquistasPossiveis = (int?)null,
        conquistasObtidas = (int?)null,
        adicionarBiblioteca = false,
        iniciadoEm,
        avaliacao
    };

    private sealed record AcompanhamentoResponse(int Id, string Titulo, string Status, DateTime? IniciadoEm, int? Avaliacao);
    private sealed record ResumoResponse(int Total, int Zerados, int Dropados, int NaoTerminados, int Pausados, int Completos100, int NaoIniciados);
    private sealed record JogoBibliotecaResponse(int JogoId, string Titulo, PlataformaBibliotecaResponse[] Plataformas);
    private sealed record PlataformaBibliotecaResponse(string Nome, AcompanhamentoBibliotecaResponse? Acompanhamento);
    private sealed record AcompanhamentoBibliotecaResponse(string Status, DateTime? IniciadoEm, int? Avaliacao);
    private sealed record DashboardResponse(DashboardResumoResponse Resumo);
    private sealed record DashboardResumoResponse(int JogosZerados, decimal HorasZeradas);
}
