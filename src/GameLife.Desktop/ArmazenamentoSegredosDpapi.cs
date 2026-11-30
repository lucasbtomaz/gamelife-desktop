using System.IO;
using System.Security.Cryptography;
using System.Text;
using gamelife_api.Services.Seguranca;

namespace GameLife.Desktop;

/// <summary>
/// Guarda cada segredo em "{diretorio}/{nome}.key", cifrado com DPAPI no escopo do
/// usuário do Windows. Só o mesmo usuário, no mesmo computador, consegue ler.
/// </summary>
public sealed class ArmazenamentoSegredosDpapi : IArmazenamentoSegredos
{
    private static readonly byte[] Entropia = Encoding.UTF8.GetBytes("GameLife.Segredos.v1");
    private readonly string _diretorio;

    public ArmazenamentoSegredosDpapi(string diretorio) =>
        _diretorio = Path.GetFullPath(diretorio);

    public async Task<string?> ObterAsync(string nome, CancellationToken cancellationToken)
    {
        var caminho = Caminho(nome);
        if (!File.Exists(caminho)) return null;
        var cifrado = await File.ReadAllBytesAsync(caminho, cancellationToken);
        var aberto = ProtectedData.Unprotect(cifrado, Entropia, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(aberto);
    }

    public async Task SalvarAsync(string nome, string valor, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_diretorio);
        var cifrado = ProtectedData.Protect(Encoding.UTF8.GetBytes(valor), Entropia, DataProtectionScope.CurrentUser);
        var temporario = Caminho(nome) + ".tmp";
        await File.WriteAllBytesAsync(temporario, cifrado, cancellationToken);
        File.Move(temporario, Caminho(nome), overwrite: true);
    }

    public Task RemoverAsync(string nome, CancellationToken cancellationToken)
    {
        var caminho = Caminho(nome);
        if (File.Exists(caminho)) File.Delete(caminho);
        return Task.CompletedTask;
    }

    private string Caminho(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || nome.Contains(".."))
            throw new ArgumentException("Nome de segredo inválido.", nameof(nome));
        return Path.Combine(_diretorio, nome + ".key");
    }
}
