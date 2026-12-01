using gamelife_api.Contracts;
using gamelife_api.Services;

namespace gamelife_api.Importacao.Zerados;

/// <summary>Sugere qual coluna da planilha corresponde a cada campo e valida o mapeamento escolhido.</summary>
public static class MapeamentoColunasZerados
{
    private static readonly (string Campo, string[] Nomes)[] Sinonimos =
    [
        ("Titulo", ["TITULO", "JOGO", "NOME", "NOMEDOJOGO", "GAME", "TITLE", "NAME"]),
        ("Plataforma", ["PLATAFORMA", "PLATFORM", "CONSOLE", "LOJA", "SISTEMA", "STORE"]),
        ("DataZerado", ["DATAZERADO", "ZERADOEM", "DATAEMQUEZEROU", "DATAQUEZEREI", "DATADECONCLUSAO", "CONCLUIDOEM",
            "FINALIZADOEM", "TERMINADOEM", "DATADOZERAMENTO", "DATA", "COMPLETEDON", "COMPLETED", "FINISHEDON",
            "FINISHED", "BEATEN", "DATE"]),
        ("AnoZerado", ["ANOZERADO", "ANOEMQUEZEROU", "ANOQUEZEREI", "ANODECONCLUSAO", "ANO", "YEAR"]),
        ("Horas", ["HORAS", "HORASJOGADAS", "TEMPO", "TEMPODEJOGO", "TEMPOEMHORAS", "DURACAO", "HOURS", "PLAYTIME"]),
        ("ConquistasObtidas", ["CONQUISTASOBTIDAS", "CONQUISTAS", "TROFEUSOBTIDOS", "TROFEUS", "OBTIDAS",
            "ACHIEVEMENTSUNLOCKED", "ACHIEVEMENTS"]),
        ("ConquistasPossiveis", ["CONQUISTASPOSSIVEIS", "TOTALDECONQUISTAS", "TOTALCONQUISTAS", "CONQUISTASTOTAIS",
            "TROFEUSTOTAIS", "TOTALDETROFEUS", "POSSIVEIS", "TOTALACHIEVEMENTS"]),
        ("Identificador", ["APPID", "STEAMAPPID", "IDSTEAM", "IDENTIFICADOR", "IDNAPLATAFORMA", "ID"])
    ];

    public static MapeamentoZeradosRequest Sugerir(IReadOnlyList<string> cabecalho)
    {
        var chaves = cabecalho.Select(BibliotecaService.NormalizarTitulo).ToArray();
        var usadas = new HashSet<int>();
        var escolhidas = new Dictionary<string, int?>();

        foreach (var (campo, nomes) in Sinonimos)
        {
            int? escolhida = null;
            foreach (var nome in nomes)
            {
                var indice = Array.FindIndex(chaves, chave => chave == nome);
                if (indice >= 0 && !usadas.Contains(indice))
                {
                    escolhida = indice;
                    break;
                }
            }

            if (escolhida.HasValue) usadas.Add(escolhida.Value);
            escolhidas[campo] = escolhida;
        }

        return new MapeamentoZeradosRequest(
            escolhidas["Titulo"], escolhidas["Plataforma"], escolhidas["DataZerado"], escolhidas["AnoZerado"],
            escolhidas["Horas"], escolhidas["ConquistasObtidas"], escolhidas["ConquistasPossiveis"],
            escolhidas["Identificador"]);
    }

    public static IReadOnlyList<string> Validar(MapeamentoZeradosRequest mapeamento, int quantidadeColunas)
    {
        var erros = new List<string>();
        var campos = new (string Rotulo, int? Indice)[]
        {
            ("Título", mapeamento.Titulo),
            ("Plataforma", mapeamento.Plataforma),
            ("Data em que zerou", mapeamento.DataZerado),
            ("Ano em que zerou", mapeamento.AnoZerado),
            ("Horas", mapeamento.Horas),
            ("Conquistas obtidas", mapeamento.ConquistasObtidas),
            ("Conquistas possíveis", mapeamento.ConquistasPossiveis),
            ("Identificador na plataforma", mapeamento.Identificador)
        };

        foreach (var (rotulo, indice) in campos)
        {
            if (indice is { } valor && (valor < 0 || valor >= quantidadeColunas))
                erros.Add($"A coluna escolhida para \"{rotulo}\" não existe no arquivo.");
        }

        foreach (var repetida in campos.Where(item => item.Indice.HasValue).GroupBy(item => item.Indice).Where(grupo => grupo.Count() > 1))
            erros.Add($"A mesma coluna foi usada em mais de um campo: {string.Join(", ", repetida.Select(item => item.Rotulo))}.");

        if (mapeamento.Titulo is null)
            erros.Add("Escolha a coluna com o título do jogo.");
        if (mapeamento.Plataforma is null)
            erros.Add("Escolha a coluna com a plataforma.");
        if (mapeamento.DataZerado is null && mapeamento.AnoZerado is null)
            erros.Add("Escolha a coluna com a data ou o ano em que o jogo foi zerado.");

        return erros;
    }
}
