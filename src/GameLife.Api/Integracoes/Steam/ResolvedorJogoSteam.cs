using System.Globalization;
using System.Text;
using gamelife_api.Services;

namespace gamelife_api.Integracoes.Steam;

public abstract record DecisaoVinculoSteam
{
    /// <summary>O AppID pertence a um jogo que já existe.</summary>
    public sealed record Vincular(int JogoId, bool Automatico) : DecisaoVinculoSteam;

    /// <summary>Nada parecido no GameLife: criar uma ficha nova.</summary>
    public sealed record CriarJogo : DecisaoVinculoSteam;

    /// <summary>Parecido ou ambíguo: o usuário decide na fila de revisão.</summary>
    public sealed record Revisar(int? JogoSugeridoId) : DecisaoVinculoSteam;

    /// <summary>Já existe pendência aberta para este AppID.</summary>
    public sealed record Aguardar : DecisaoVinculoSteam;
}

/// <summary>
/// Decide a qual ficha um AppID pertence. É lógica pura: recebe os dados já
/// carregados e não toca no banco, o que facilita testar cada regra.
/// </summary>
public sealed class ResolvedorJogoSteam
{
    private static readonly string[] PalavrasDeEdicao =
    [
        "GAME OF THE YEAR EDITION", "GAME OF THE YEAR", "GOTY EDITION", "GOTY",
        "DEFINITIVE EDITION", "COMPLETE EDITION", "DELUXE EDITION", "ULTIMATE EDITION",
        "GOLD EDITION", "ENHANCED EDITION", "SPECIAL EDITION", "ANNIVERSARY EDITION",
        "DIRECTORS CUT", "DIRECTOR S CUT", "REMASTERED", "REMASTER", "EDITION",
        "DEFINITIVE", "COMPLETE", "DELUXE", "ULTIMATE", "ENHANCED"
    ];

    private readonly Dictionary<int, int> _vinculos;
    private readonly HashSet<int> _appIdsEmEspera;
    private readonly Dictionary<string, HashSet<int>> _porChaveExata = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<int>> _porChaveSolta = new(StringComparer.Ordinal);

    public ResolvedorJogoSteam(
        IEnumerable<(int Id, string Titulo)> jogos,
        IReadOnlyDictionary<int, int> vinculos,
        IReadOnlySet<int> appIdsPendentes)
    {
        _vinculos = new Dictionary<int, int>(vinculos);
        _appIdsEmEspera = [.. appIdsPendentes];
        foreach (var (id, titulo) in jogos)
            IndexarTitulo(id, titulo);
    }

    public bool ConheceVinculo(int appId) => _vinculos.ContainsKey(appId);

    public bool EstaEmEspera(int appId) => _appIdsEmEspera.Contains(appId);

    /// <summary>Informa um vínculo criado durante a sincronização (e o título, se a ficha for nova).</summary>
    public void Registrar(int appId, int jogoId, string? titulo)
    {
        _vinculos[appId] = jogoId;
        if (titulo is not null) IndexarTitulo(jogoId, titulo);
    }

    public void MarcarEmEspera(int appId) => _appIdsEmEspera.Add(appId);

    private void IndexarTitulo(int id, string titulo)
    {
        Adicionar(_porChaveExata, BibliotecaService.NormalizarTitulo(titulo), id);
        Adicionar(_porChaveSolta, ChaveSolta(titulo), id);
    }

    private static void Adicionar(Dictionary<string, HashSet<int>> indice, string chave, int id)
    {
        if (chave.Length == 0) return;
        if (!indice.TryGetValue(chave, out var ids)) indice[chave] = ids = [];
        ids.Add(id);
    }

    private static int[] Buscar(Dictionary<string, HashSet<int>> indice, string chave) =>
        chave.Length > 0 && indice.TryGetValue(chave, out var ids) ? [.. ids.Order()] : [];

    public DecisaoVinculoSteam Resolver(int appId, string nomeSteam)
    {
        if (_vinculos.TryGetValue(appId, out var jogoVinculado))
            return new DecisaoVinculoSteam.Vincular(jogoVinculado, Automatico: false);

        if (_appIdsEmEspera.Contains(appId))
            return new DecisaoVinculoSteam.Aguardar();

        var exata = BibliotecaService.NormalizarTitulo(nomeSteam);
        if (exata.Length == 0)
            return new DecisaoVinculoSteam.Revisar(null);

        var exatos = Buscar(_porChaveExata, exata);
        if (exatos.Length == 1)
            return new DecisaoVinculoSteam.Vincular(exatos[0], Automatico: true);
        if (exatos.Length > 1)
            return new DecisaoVinculoSteam.Revisar(exatos[0]);

        var solta = ChaveSolta(nomeSteam);
        var parecidos = Buscar(_porChaveSolta, solta);
        return parecidos.Length > 0
            ? new DecisaoVinculoSteam.Revisar(parecidos[0])
            : new DecisaoVinculoSteam.CriarJogo();
    }

    /// <summary>
    /// Chave que ignora acentos, símbolos e sufixos de edição.
    /// "DARK SOULS™ III: Deluxe Edition" e "Dark Souls III" geram a mesma chave,
    /// mas "Hades" e "Hades II" continuam diferentes.
    /// </summary>
    public static string ChaveSolta(string? titulo)
    {
        if (string.IsNullOrWhiteSpace(titulo)) return string.Empty;
        var decomposto = BibliotecaService.RemoverMarcas(titulo).Normalize(NormalizationForm.FormKC).Normalize(NormalizationForm.FormD);
        var palavras = new StringBuilder(decomposto.Length);
        foreach (var caractere in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caractere) == UnicodeCategory.NonSpacingMark) continue;
            palavras.Append(char.IsLetterOrDigit(caractere) ? char.ToUpperInvariant(caractere) : ' ');
        }

        var texto = " " + string.Join(' ', palavras.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
        foreach (var edicao in PalavrasDeEdicao)
            texto = texto.Replace(" " + edicao + " ", " ", StringComparison.Ordinal);

        return texto.Replace(" ", string.Empty, StringComparison.Ordinal);
    }
}
