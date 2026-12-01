using gamelife_api.Importacao.Zerados;

namespace gamelife_api.Tests.Importacao;

public sealed class LeitorCsvTests
{
    [Fact]
    public void DetectaPontoEVirgulaDoExcelEmPortugues()
    {
        var tabela = LeitorCsv.Ler("﻿Jogo;Plataforma;Zerado em\r\nHades;PC;10/02/2021\r\n");

        Assert.Equal(';', tabela.Delimitador);
        Assert.Equal(["Jogo", "Plataforma", "Zerado em"], tabela.Cabecalho);
        Assert.Equal(["Hades", "PC", "10/02/2021"], tabela.Linhas.Single().Campos);
        Assert.Equal(2, tabela.Linhas.Single().Numero);
    }

    [Fact]
    public void AceitaVirgulaComAspasEQuebraDeLinhaDentroDoCampo()
    {
        var tabela = LeitorCsv.Ler("Título,Plataforma,Ano\n\"Ori, the Will\nof the Wisps\",Xbox,2020\n\"Diga \"\"oi\"\"\",PC,2019\n");

        Assert.Equal(',', tabela.Delimitador);
        Assert.Equal("Ori, the Will\nof the Wisps", tabela.Linhas[0].Campos[0]);
        Assert.Equal("Diga \"oi\"", tabela.Linhas[1].Campos[0]);
        Assert.Equal(4, tabela.Linhas[1].Numero);
    }

    [Fact]
    public void RespeitaLinhaSepDoExcelEPulaLinhasVazias()
    {
        var tabela = LeitorCsv.Ler("sep=,\nJogo,Plataforma\n\n , \nCeleste,Switch\n");

        Assert.Equal(',', tabela.Delimitador);
        Assert.Equal(["Jogo", "Plataforma"], tabela.Cabecalho);
        Assert.Equal(5, tabela.Linhas.Single().Numero);
    }

    [Theory]
    [InlineData("", "vazio")]
    [InlineData("Jogo;Plataforma;Ano\n", "só tem o cabeçalho")]
    [InlineData("Jogo;Plataforma\n\"Hades;PC\n", "aspas")]
    public void ArquivoInvalidoExplicaOMotivo(string conteudo, string trecho)
    {
        var erro = Assert.Throws<ArquivoCsvInvalidoException>(() => LeitorCsv.Ler(conteudo));
        Assert.Contains(trecho, erro.Message);
    }
}

public sealed class ValoresZeradoTests
{
    private static readonly DateTime Hoje = new(2026, 12, 1);

    [Theory]
    [InlineData("14/08/2026", 2026, 8, 14, PrecisaoData.Dia)]
    [InlineData("2023-05-07", 2023, 5, 7, PrecisaoData.Dia)]
    [InlineData("3/1/2020", 2020, 1, 3, PrecisaoData.Dia)]
    [InlineData("05/2022", 2022, 5, 1, PrecisaoData.Mes)]
    [InlineData("2019", 2019, 1, 1, PrecisaoData.Ano)]
    public void LeDatasEAnos(string texto, int ano, int mes, int dia, PrecisaoData precisao)
    {
        Assert.True(ValoresZerado.TentarLerData(texto, Hoje, out var data, out var erro));
        Assert.Null(erro);
        Assert.Equal(new DateTime(ano, mes, dia), data.Data);
        Assert.Equal(precisao, data.Precisao);
    }

    [Theory]
    [InlineData("31/02/2021", "não reconhecida")]
    [InlineData("ontem", "não reconhecida")]
    [InlineData("2027", "futuro")]
    [InlineData("1965", "anterior")]
    public void RecusaDatasInvalidas(string texto, string trecho)
    {
        Assert.False(ValoresZerado.TentarLerData(texto, Hoje, out _, out var erro));
        Assert.Contains(trecho, erro);
    }

    [Theory]
    [InlineData("12,5", 12.5)]
    [InlineData("12.5", 12.5)]
    [InlineData("1.234,5", 1234.5)]
    [InlineData("40h", 40)]
    [InlineData("12:30", 12.5)]
    public void LeHoras(string texto, double esperado)
    {
        Assert.True(ValoresZerado.TentarLerHoras(texto, out var horas, out _));
        Assert.Equal((decimal)esperado, horas);
    }

    [Fact]
    public void HorasNegativasOuTextoSaoErro()
    {
        Assert.False(ValoresZerado.TentarLerHoras("-3", out _, out _));
        Assert.False(ValoresZerado.TentarLerHoras("muitas", out _, out _));
        Assert.True(ValoresZerado.TentarLerHoras("", out var vazio, out _));
        Assert.Null(vazio);
    }

    [Fact]
    public void ConquistasAceitamParNumaColunaSo()
    {
        Assert.True(ValoresZerado.TentarLerConquistas("12/50", "", out var obtidas, out var possiveis, out _, out _));
        Assert.Equal(12, obtidas);
        Assert.Equal(50, possiveis);
    }

    [Fact]
    public void ConquistasObtidasSemTotalViramAviso()
    {
        Assert.True(ValoresZerado.TentarLerConquistas("12", "", out var obtidas, out _, out _, out var aviso));
        Assert.Null(obtidas);
        Assert.NotNull(aviso);
    }

    [Fact]
    public void ConquistasObtidasMaioresQueTotalSaoErro()
    {
        Assert.False(ValoresZerado.TentarLerConquistas("51", "50", out _, out _, out var erro, out _));
        Assert.Contains("maiores", erro);
    }
}
