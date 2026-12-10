using System.Net.Http.Json;
using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Models;
using gamelife_api.Models.Steam;
using Microsoft.Extensions.DependencyInjection;

namespace gamelife_api.Tests.Api;

public sealed class RetrospectivaEndpointsTests : IDisposable
{
    private readonly GameLifeApiFactory _factory = new();
    private readonly HttpClient _client;

    public RetrospectivaEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task Semear(Action<GameLifeDbContext> semear)
    {
        using var escopo = _factory.Services.CreateScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<GameLifeDbContext>();
        semear(contexto);
        await contexto.SaveChangesAsync();
    }

    [Fact]
    public async Task JuntaAcompanhamentoManualComDadosDaSteam()
    {
        var ultimaVez = new DateTime(2024, 8, 20, 0, 0, 0, DateTimeKind.Utc);
        var cemPorCento = new DateTime(2024, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        await Semear(contexto =>
        {
            var steam = new Canal { Nome = "Steam", PermitePosse = true };
            var ps4 = new Canal { Nome = "PlayStation 4", PermitePosse = true };
            var hades = new Jogo { Titulo = "Hades", AnoLancamento = 2020 };
            var rdr2 = new Jogo { Titulo = "Red Dead Redemption 2" };
            var conta = new ContaSteam { SteamId = "76561198000000001", Apelido = "Principal" };
            contexto.AddRange(steam, ps4, hades, rdr2, conta);
            contexto.VinculosSteamJogos.AddRange(
                new VinculoSteamJogo { AppId = 1145360, Jogo = hades },
                new VinculoSteamJogo { AppId = 999, Jogo = hades });
            contexto.DadosContasSteamJogos.AddRange(
                new DadosContaSteamJogo { ContaSteam = conta, AppId = 1145360, MinutosJogados = 600, UltimaVezJogado = ultimaVez, CemPorCentoEm = cemPorCento },
                new DadosContaSteamJogo { ContaSteam = conta, AppId = 999, MinutosJogados = 5, UltimaVezJogado = ultimaVez.AddDays(-30) });
            contexto.AcompanhamentosJogos.AddRange(
                new AcompanhamentoJogo { Jogo = hades, Canal = steam, Status = StatusAcompanhamentoJogo.Completo100, TempoEmHoras = 10m },
                new AcompanhamentoJogo
                {
                    Jogo = rdr2,
                    Canal = ps4,
                    Status = StatusAcompanhamentoJogo.Zerado,
                    IniciadoEm = new DateTime(2020, 1, 5),
                    DataStatus = new DateTime(2020, 3, 10),
                    TempoEmHoras = 80m,
                    Avaliacao = 10
                });
        });

        var itens = await _client.GetFromJsonAsync<List<ItemRetrospectivaResponse>>("/api/retrospectiva");

        Assert.NotNull(itens);
        Assert.Equal(2, itens!.Count);
        var hades = Assert.Single(itens, item => item.Titulo == "Hades");
        Assert.True(hades.SincronizadoSteam);
        Assert.Equal(1145360, hades.AppIdSteam);
        Assert.Equal(ultimaVez, hades.UltimaVezJogadoSteam);
        Assert.Equal(cemPorCento, hades.CemPorCentoEm);
        Assert.Equal(2020, hades.AnoLancamento);
        Assert.Equal("Completo100", hades.Status);

        var rdr2 = Assert.Single(itens, item => item.Titulo == "Red Dead Redemption 2");
        Assert.False(rdr2.SincronizadoSteam);
        Assert.Null(rdr2.AppIdSteam);
        Assert.Null(rdr2.UltimaVezJogadoSteam);
        Assert.Equal("PlayStation 4", rdr2.Plataforma);
        Assert.Equal(new DateTime(2020, 3, 10), rdr2.DataStatus);
        Assert.Equal(10, rdr2.Avaliacao);
    }

    [Fact]
    public async Task DatasDaSteamNaoContaminamOutraPlataformaDoMesmoJogo()
    {
        await Semear(contexto =>
        {
            var steam = new Canal { Nome = "STEAM", PermitePosse = true };
            var ps5 = new Canal { Nome = "PlayStation 5", PermitePosse = true };
            var jogo = new Jogo { Titulo = "Elden Ring" };
            var conta = new ContaSteam { SteamId = "76561198000000002", Apelido = "Outra" };
            contexto.AddRange(steam, ps5, jogo, conta);
            contexto.VinculosSteamJogos.Add(new VinculoSteamJogo { AppId = 1245620, Jogo = jogo });
            contexto.DadosContasSteamJogos.Add(new DadosContaSteamJogo
            {
                ContaSteam = conta, AppId = 1245620, MinutosJogados = 120, UltimaVezJogado = new DateTime(2025, 2, 1)
            });
            contexto.AcompanhamentosJogos.Add(new AcompanhamentoJogo { Jogo = jogo, Canal = ps5, Status = StatusAcompanhamentoJogo.Dropado });
        });

        var itens = await _client.GetFromJsonAsync<List<ItemRetrospectivaResponse>>("/api/retrospectiva");

        var item = Assert.Single(itens!);
        Assert.Equal(1245620, item.AppIdSteam);
        Assert.False(item.SincronizadoSteam);
        Assert.Null(item.UltimaVezJogadoSteam);
        Assert.Equal("Dropado", item.Status);
    }

    [Fact]
    public async Task SemAcompanhamentosDevolveListaVazia()
    {
        var itens = await _client.GetFromJsonAsync<List<ItemRetrospectivaResponse>>("/api/retrospectiva");

        Assert.Empty(itens!);
    }
}
