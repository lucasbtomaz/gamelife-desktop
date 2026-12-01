using System.Globalization;
using System.Text;

namespace gamelife_api.Models;

public enum Ecossistema
{
    PlayStation,
    Xbox,
    Nintendo,
    PC,
    Mobile
}

public enum TipoPlataforma
{
    Desconhecido,
    Loja,
    Dispositivo
}

public sealed record LojaCatalogo(
    string Codigo,
    string Nome,
    Ecossistema? Ecossistema,
    bool PermiteConta,
    bool PermitePreco,
    string[] Apelidos);

public sealed record DispositivoCatalogo(
    string Codigo,
    string Nome,
    Ecossistema Ecossistema,
    string[] Apelidos);

public sealed record ClassificacaoPlataforma(
    TipoPlataforma Tipo,
    string? LojaCodigo,
    IReadOnlyList<string> Dispositivos);

// Catálogo fixo e versionado no código. Os códigos são estáveis: o banco guarda o código,
// nunca o nome exibido, para que renomear um item não altere os dados do usuário.
public static class PlataformaCatalogo
{
    public static IReadOnlyList<LojaCatalogo> Lojas { get; } =
    [
        new("playstation-store", "PlayStation Store", Ecossistema.PlayStation, true, true, ["PSN", "PLAYSTATION STORE", "PLAYSTATION NETWORK", "PS STORE"]),
        new("microsoft-store", "Microsoft Store (Xbox)", Ecossistema.Xbox, true, true, ["XBOX", "MICROSOFT STORE", "XBOX STORE", "XBOX LIVE", "MICROSOFT"]),
        new("nintendo-eshop", "Nintendo eShop", Ecossistema.Nintendo, true, true, ["NINTENDO", "ESHOP", "NINTENDO ESHOP"]),
        new("steam", "Steam", Ecossistema.PC, true, true, ["STEAM"]),
        new("epic", "Epic Games Store", Ecossistema.PC, true, true, ["EPIC", "EPIC GAMES", "EPIC GAMES STORE"]),
        new("ea-app", "EA app", Ecossistema.PC, true, true, ["EA", "EA APP", "ORIGIN", "ELECTRONIC ARTS"]),
        new("battle-net", "Battle.net", Ecossistema.PC, true, true, ["BLIZZARD", "BATTLE.NET", "BATTLENET", "BATTLE NET"]),
        new("gog", "GOG", Ecossistema.PC, true, true, ["GOG", "GOG GALAXY"]),
        new("ubisoft-connect", "Ubisoft Connect", Ecossistema.PC, true, true, ["UBISOFT", "UBISOFT CONNECT", "UPLAY"]),
        new("amazon", "Amazon Games / Prime Gaming", Ecossistema.PC, true, false, ["AMAZON", "AMAZON PRIME", "PRIME GAMING", "AMAZON GAMES", "AMAZON LUNA"]),
        new("google-play", "Google Play", Ecossistema.Mobile, true, true, ["PLAY STORE", "GOOGLE PLAY"]),
        new("nuuvem", "Nuuvem", null, false, true, ["NUUVEM"])
    ];

    public static IReadOnlyList<DispositivoCatalogo> Dispositivos { get; } =
    [
        new("ps1", "PlayStation", Ecossistema.PlayStation, ["PLAYSTATION 1", "PS1", "PSONE", "PS ONE"]),
        new("ps2", "PlayStation 2", Ecossistema.PlayStation, ["PLAYSTATION 2", "PS2"]),
        new("ps3", "PlayStation 3", Ecossistema.PlayStation, ["PLAYSTATION 3", "PS3"]),
        new("ps4", "PlayStation 4", Ecossistema.PlayStation, ["PLAYSTATION 4", "PS4"]),
        new("ps5", "PlayStation 5", Ecossistema.PlayStation, ["PLAYSTATION 5", "PS5"]),
        new("psp", "PSP", Ecossistema.PlayStation, ["PSP"]),
        new("ps-vita", "PS Vita", Ecossistema.PlayStation, ["PS VITA", "PSVITA", "PLAYSTATION VITA"]),
        new("xbox-original", "Xbox (original)", Ecossistema.Xbox, ["XBOX ORIGINAL", "XBOX CLASSICO"]),
        new("xbox-360", "Xbox 360", Ecossistema.Xbox, ["XBOX 360", "X360"]),
        new("xbox-one", "Xbox One", Ecossistema.Xbox, ["XBOX ONE"]),
        new("xbox-series-s", "Xbox Series S", Ecossistema.Xbox, ["XBOX SERIES S"]),
        new("xbox-series-x", "Xbox Series X", Ecossistema.Xbox, ["XBOX SERIES X"]),
        new("wii", "Wii", Ecossistema.Nintendo, ["WII", "NINTENDO WII"]),
        new("wii-u", "Wii U", Ecossistema.Nintendo, ["WII U", "NINTENDO WII U"]),
        new("3ds", "Nintendo 3DS", Ecossistema.Nintendo, ["3DS", "NINTENDO 3DS"]),
        new("switch", "Nintendo Switch", Ecossistema.Nintendo, ["NINTENDO SWITCH", "SWITCH", "SWITCH 1", "NINTENDO SWITCH 1"]),
        new("switch-2", "Nintendo Switch 2", Ecossistema.Nintendo, ["NINTENDO SWITCH 2", "SWITCH 2"]),
        new("pc", "PC", Ecossistema.PC, ["PC", "WINDOWS", "COMPUTADOR"]),
        new("mobile", "Celular", Ecossistema.Mobile, ["CELULAR", "MOBILE", "ANDROID", "IOS"])
    ];

    // Nomes antigos que cobrem mais de um console.
    private static readonly Dictionary<string, string[]> DispositivosAgrupados = new(StringComparer.Ordinal)
    {
        [Chave("XBOX SERIES X|S")] = ["xbox-series-s", "xbox-series-x"],
        [Chave("XBOX SERIES")] = ["xbox-series-s", "xbox-series-x"]
    };

    private static readonly Dictionary<string, string> LojasPorApelido = Lojas
        .SelectMany(loja => loja.Apelidos.Append(loja.Nome).Append(loja.Codigo).Select(apelido => (Chave(apelido), loja.Codigo)))
        .DistinctBy(item => item.Item1)
        .ToDictionary(item => item.Item1, item => item.Codigo, StringComparer.Ordinal);

    private static readonly Dictionary<string, string> DispositivosPorApelido = Dispositivos
        .SelectMany(item => item.Apelidos.Append(item.Nome).Append(item.Codigo).Select(apelido => (Chave(apelido), item.Codigo)))
        .Where(item => !LojasPorApelido.ContainsKey(item.Item1))
        .DistinctBy(item => item.Item1)
        .ToDictionary(item => item.Item1, item => item.Codigo, StringComparer.Ordinal);

    public static LojaCatalogo? ObterLoja(string? codigo) =>
        Lojas.FirstOrDefault(item => item.Codigo == codigo);

    public static DispositivoCatalogo? ObterDispositivo(string? codigo) =>
        Dispositivos.FirstOrDefault(item => item.Codigo == codigo);

    public static LojaCatalogo? LojaDoEcossistema(Ecossistema ecossistema) => ecossistema switch
    {
        Ecossistema.PlayStation => ObterLoja("playstation-store"),
        Ecossistema.Xbox => ObterLoja("microsoft-store"),
        Ecossistema.Nintendo => ObterLoja("nintendo-eshop"),
        _ => null
    };

    public static ClassificacaoPlataforma Classificar(string? nome)
    {
        var chave = Chave(nome);
        if (LojasPorApelido.TryGetValue(chave, out var loja))
            return new(TipoPlataforma.Loja, loja, []);
        if (DispositivosAgrupados.TryGetValue(chave, out var grupo))
            return new(TipoPlataforma.Dispositivo, null, grupo);
        if (DispositivosPorApelido.TryGetValue(chave, out var dispositivo))
            return new(TipoPlataforma.Dispositivo, null, [dispositivo]);
        return new(TipoPlataforma.Desconhecido, null, []);
    }

    private static string Chave(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return string.Empty;
        var decomposto = valor.Trim().Normalize(NormalizationForm.FormD);
        var chave = new StringBuilder(decomposto.Length);
        foreach (var caractere in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caractere) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(caractere)) chave.Append(char.ToUpperInvariant(caractere));
        }
        return chave.ToString();
    }
}
