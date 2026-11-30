using System.Text;
using GameLife.Desktop;

namespace gamelife_api.Tests.Steam;

public sealed class ArmazenamentoSegredosDpapiTests : IDisposable
{
    private readonly string _diretorio = Path.Combine(Path.GetTempPath(), $"GameLifeSegredos-{Guid.NewGuid():N}");

    [Fact]
    public async Task GuardaCifradoELeDeVolta()
    {
        var armazenamento = new ArmazenamentoSegredosDpapi(_diretorio);
        const string chave = "0123456789ABCDEF0123456789ABCDEF";

        await armazenamento.SalvarAsync("steam-api", chave, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(Path.Combine(_diretorio, "steam-api.key"));
        Assert.DoesNotContain(chave, Encoding.UTF8.GetString(bytes));
        Assert.Equal(chave, await new ArmazenamentoSegredosDpapi(_diretorio).ObterAsync("steam-api", CancellationToken.None));
    }

    [Fact]
    public async Task RemoverApagaOArquivo()
    {
        var armazenamento = new ArmazenamentoSegredosDpapi(_diretorio);
        await armazenamento.SalvarAsync("steam-api", "valor", CancellationToken.None);

        await armazenamento.RemoverAsync("steam-api", CancellationToken.None);

        Assert.Null(await armazenamento.ObterAsync("steam-api", CancellationToken.None));
    }

    [Fact]
    public async Task RecusaNomeQueSaiDaPasta()
    {
        var armazenamento = new ArmazenamentoSegredosDpapi(_diretorio);

        await Assert.ThrowsAsync<ArgumentException>(
            () => armazenamento.SalvarAsync("../fora", "valor", CancellationToken.None));
    }

    public void Dispose()
    {
        if (Directory.Exists(_diretorio)) Directory.Delete(_diretorio, recursive: true);
    }
}
