using System.Net;
using System.Net.Http.Json;
using gamelife_api.Contracts;
using gamelife_api.Tests.Api;
using Microsoft.AspNetCore.Mvc;

namespace gamelife_api.Tests.Importacao;

public sealed class ImportacaoZeradosEndpointsTests : IDisposable
{
    private const string Csv = "Jogo;Plataforma;Ano\nHades;PC;2021\nCeleste;Switch;2019\n";
    private readonly GameLifeApiFactory _factory = new();
    private readonly HttpClient _client;

    public ImportacaoZeradosEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<AnaliseImportacaoZeradosResponse> AnalisarAsync()
    {
        var resposta = await _client.PostAsJsonAsync("/api/importacao-zerados/analisar", new { conteudo = Csv });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<AnaliseImportacaoZeradosResponse>())!;
    }

    [Fact]
    public async Task PreviaEImportacaoAparecemNoAcompanhamento()
    {
        var analise = await AnalisarAsync();
        Assert.Equal(["Jogo", "Plataforma", "Ano"], analise.Colunas);
        Assert.Equal(2, analise.Contagem.Novos);

        var resposta = await _client.PostAsJsonAsync("/api/importacao-zerados/importar",
            new { conteudo = Csv, mapeamento = analise.Mapeamento, assinatura = analise.Assinatura, decisoes = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var resultado = await resposta.Content.ReadFromJsonAsync<ResultadoImportacaoZeradosResponse>();
        Assert.Equal(2, resultado!.Importados);
        var acompanhamentos = await _client.GetFromJsonAsync<AcompanhamentoJogoResponse[]>("/api/acompanhamentos-jogos");
        Assert.All(acompanhamentos!, item => Assert.Equal("Zerado", item.Status));
        Assert.Equal(["Celeste", "Hades"], acompanhamentos!.Select(item => item.Titulo));
    }

    [Fact]
    public async Task AssinaturaDiferenteDevolve409()
    {
        var analise = await AnalisarAsync();

        var resposta = await _client.PostAsJsonAsync("/api/importacao-zerados/importar",
            new { conteudo = Csv, mapeamento = analise.Mapeamento, assinatura = "00", decisoes = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("prévia", problema!.Detail);
    }

    [Fact]
    public async Task ArquivoSemJogosDevolveErroNaPreviaE400AoImportar()
    {
        const string soCabecalho = "Jogo;Plataforma;Ano\n";
        var previa = await _client.PostAsJsonAsync("/api/importacao-zerados/analisar", new { conteudo = soCabecalho });
        var analise = await previa.Content.ReadFromJsonAsync<AnaliseImportacaoZeradosResponse>();
        Assert.Contains("cabeçalho", analise!.ErrosArquivo.Single());

        var resposta = await _client.PostAsJsonAsync("/api/importacao-zerados/importar",
            new { conteudo = soCabecalho, assinatura = analise.Assinatura });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await _client.GetFromJsonAsync<AcompanhamentoJogoResponse[]>("/api/acompanhamentos-jogos"))!);
    }

    [Fact]
    public async Task ConteudoEmBrancoEhRecusado()
    {
        var resposta = await _client.PostAsJsonAsync("/api/importacao-zerados/analisar", new { conteudo = " " });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
