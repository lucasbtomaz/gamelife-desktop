using gamelife_api.Integracoes.Steam;

namespace gamelife_api.Tests.Steam;

public sealed class ResolvedorJogoSteamTests
{
    private static ResolvedorJogoSteam Criar(
        (int Id, string Titulo)[] jogos,
        Dictionary<int, int>? vinculos = null,
        HashSet<int>? emEspera = null) =>
        new(jogos, vinculos ?? [], emEspera ?? []);

    [Fact]
    public void AppIdJaVinculadoUsaAFichaDoVinculo()
    {
        var resolvedor = Criar([(1, "Outro nome")], new Dictionary<int, int> { [620] = 1 });

        var decisao = resolvedor.Resolver(620, "Portal 2");

        Assert.Equal(new DecisaoVinculoSteam.Vincular(1, Automatico: false), decisao);
    }

    [Theory]
    [InlineData("The Witcher® 3: Wild Hunt", "The Witcher 3: Wild Hunt")]
    [InlineData("DARK SOULS™ III", "Dark Souls III")]
    [InlineData("Marvel's Spider-Man Remastered", "Marvels Spider Man Remastered")]
    public void TituloIgualAposNormalizarVinculaSozinho(string nomeSteam, string tituloGameLife)
    {
        var resolvedor = Criar([(7, tituloGameLife)]);

        Assert.Equal(new DecisaoVinculoSteam.Vincular(7, Automatico: true), resolvedor.Resolver(10, nomeSteam));
    }

    [Fact]
    public void NumeracaoDiferenteNaoEhOMesmoJogo()
    {
        var resolvedor = Criar([(1, "Hades")]);

        Assert.IsType<DecisaoVinculoSteam.CriarJogo>(resolvedor.Resolver(1145350, "Hades II"));
    }

    [Theory]
    [InlineData("The Witcher 3: Wild Hunt - Game of the Year Edition")]
    [InlineData("DARK SOULS™ III: Deluxe Edition")]
    [InlineData("Dark Souls III GOTY")]
    public void EdicaoDiferenteVaiParaRevisaoComSugestao(string nomeSteam)
    {
        var resolvedor = Criar([(3, "Dark Souls III"), (4, "The Witcher 3: Wild Hunt")]);

        var decisao = Assert.IsType<DecisaoVinculoSteam.Revisar>(resolvedor.Resolver(99, nomeSteam));

        Assert.NotNull(decisao.JogoSugeridoId);
    }

    [Fact]
    public void DuasFichasComOMesmoTituloVaoParaRevisao()
    {
        var resolvedor = Criar([(5, "DOOM"), (6, "Doom")]);

        Assert.Equal(new DecisaoVinculoSteam.Revisar(5), resolvedor.Resolver(379720, "DOOM"));
    }

    [Fact]
    public void SemNadaParecidoCriaFichaNova()
    {
        var resolvedor = Criar([(1, "Celeste")]);

        Assert.IsType<DecisaoVinculoSteam.CriarJogo>(resolvedor.Resolver(1, "Hollow Knight"));
    }

    [Fact]
    public void AppIdComPendenciaAbertaAguarda()
    {
        var resolvedor = Criar([(1, "Celeste")], emEspera: [504230]);

        Assert.IsType<DecisaoVinculoSteam.Aguardar>(resolvedor.Resolver(504230, "Celeste"));
    }

    [Fact]
    public void FichaCriadaNaMesmaSincronizacaoEhReaproveitada()
    {
        var resolvedor = Criar([]);
        resolvedor.Registrar(100, 42, "Stardew Valley");

        Assert.Equal(new DecisaoVinculoSteam.Vincular(42, Automatico: false), resolvedor.Resolver(100, "Stardew Valley"));
        Assert.Equal(new DecisaoVinculoSteam.Vincular(42, Automatico: true), resolvedor.Resolver(101, "Stardew Valley"));
    }

    [Fact]
    public void ChaveSoltaIgnoraSimbolosEEdicoesMasNaoNumeros()
    {
        Assert.Equal(ResolvedorJogoSteam.ChaveSolta("Dark Souls III"), ResolvedorJogoSteam.ChaveSolta("DARK SOULS™ III: Deluxe Edition"));
        Assert.NotEqual(ResolvedorJogoSteam.ChaveSolta("Hades"), ResolvedorJogoSteam.ChaveSolta("Hades II"));
    }
}
