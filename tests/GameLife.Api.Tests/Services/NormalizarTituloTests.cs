using gamelife_api.Services;

namespace gamelife_api.Tests.Services;

public sealed class NormalizarTituloTests
{
    [Theory]
    [InlineData("DARK SOULS™ III", "Dark Souls III")]
    [InlineData("Sid Meier's Civilization® VII", "Sid Meiers Civilization VII")]
    [InlineData("Marca℠ Teste", "Marca Teste")]
    public void SimbolosDeMarcaNaoMudamATitulo(string comMarca, string semMarca)
    {
        Assert.Equal(BibliotecaService.NormalizarTitulo(semMarca), BibliotecaService.NormalizarTitulo(comMarca));
    }
}
