using gamelife_api.Models;

namespace gamelife_api.Tests.Services;

public sealed class PlataformaCatalogoTests
{
    [Fact]
    public void CodigosDoCatalogoSaoUnicosEEstaveis()
    {
        var codigos = PlataformaCatalogo.Lojas.Select(item => item.Codigo)
            .Concat(PlataformaCatalogo.Dispositivos.Select(item => item.Codigo))
            .ToList();

        Assert.Equal(codigos.Count, codigos.Distinct(StringComparer.Ordinal).Count());
        Assert.All(codigos, codigo => Assert.Matches("^[a-z0-9-]+$", codigo));
    }

    [Fact]
    public void CatalogoCobreConsolesELojasMaisComuns()
    {
        var dispositivos = PlataformaCatalogo.Dispositivos.Select(item => item.Codigo).ToHashSet();
        var lojas = PlataformaCatalogo.Lojas.Select(item => item.Codigo).ToHashSet();

        Assert.Superset(new HashSet<string> {"ps2", "ps3", "ps4", "ps5", "xbox-360", "xbox-one", "xbox-series-s", "xbox-series-x", "switch", "pc"}, dispositivos);
        Assert.Superset(new HashSet<string> {"playstation-store", "microsoft-store", "nintendo-eshop", "steam", "epic", "ea-app", "battle-net", "gog", "ubisoft-connect"}, lojas);
    }

    [Theory]
    [InlineData("PSN", "playstation-store")]
    [InlineData("XBOX", "microsoft-store")]
    [InlineData("NINTENDO", "nintendo-eshop")]
    [InlineData(" steam ", "steam")]
    [InlineData("EPIC", "epic")]
    [InlineData("EA", "ea-app")]
    [InlineData("BLIZZARD", "battle-net")]
    [InlineData("Battle.net", "battle-net")]
    [InlineData("UBISOFT", "ubisoft-connect")]
    [InlineData("AMAZON PRIME", "amazon")]
    [InlineData("PLAY STORE", "google-play")]
    [InlineData("Nuuvem", "nuuvem")]
    public void ReconheceNomesAntigosDeLojas(string nome, string loja)
    {
        var classificacao = PlataformaCatalogo.Classificar(nome);

        Assert.Equal(TipoPlataforma.Loja, classificacao.Tipo);
        Assert.Equal(loja, classificacao.LojaCodigo);
    }

    [Theory]
    [InlineData("PlayStation 5", "ps5")]
    [InlineData("PlayStation 2", "ps2")]
    [InlineData("PS4", "ps4")]
    [InlineData("Xbox One", "xbox-one")]
    [InlineData("Xbox 360", "xbox-360")]
    [InlineData("Nintendo Switch", "switch")]
    [InlineData("PC", "pc")]
    public void ReconheceNomesAntigosDeDispositivos(string nome, string dispositivo)
    {
        var classificacao = PlataformaCatalogo.Classificar(nome);

        Assert.Equal(TipoPlataforma.Dispositivo, classificacao.Tipo);
        Assert.Equal([dispositivo], classificacao.Dispositivos);
    }

    [Fact]
    public void NomeQueCobreDoisConsolesDevolveOsDoisCandidatos()
    {
        var classificacao = PlataformaCatalogo.Classificar("Xbox Series X|S");

        Assert.Equal(TipoPlataforma.Dispositivo, classificacao.Tipo);
        Assert.Equal(["xbox-series-s", "xbox-series-x"], classificacao.Dispositivos);
    }

    [Theory]
    [InlineData("Outra")]
    [InlineData("Loja desconhecida")]
    public void NomeForaDoCatalogoFicaParaRevisao(string nome)
    {
        Assert.Equal(TipoPlataforma.Desconhecido, PlataformaCatalogo.Classificar(nome).Tipo);
    }

    [Fact]
    public void LojaDeConsoleApontaParaOEcossistemaDoConsole()
    {
        Assert.Equal("playstation-store", PlataformaCatalogo.LojaDoEcossistema(Ecossistema.PlayStation)?.Codigo);
        Assert.Equal("microsoft-store", PlataformaCatalogo.LojaDoEcossistema(Ecossistema.Xbox)?.Codigo);
        Assert.Equal("nintendo-eshop", PlataformaCatalogo.LojaDoEcossistema(Ecossistema.Nintendo)?.Codigo);
        Assert.Null(PlataformaCatalogo.LojaDoEcossistema(Ecossistema.PC));
    }
}
