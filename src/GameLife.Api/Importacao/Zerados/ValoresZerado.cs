using System.Globalization;
using System.Text.RegularExpressions;
using gamelife_api.Models;

namespace gamelife_api.Importacao.Zerados;

public enum PrecisaoData
{
    Dia,
    Mes,
    Ano
}

/// <summary>Data em que o jogo foi zerado, com a precisão que a planilha informou.</summary>
public readonly record struct DataZerado(DateTime Data, PrecisaoData Precisao)
{
    /// <summary>Uma data já gravada "bate" com a do arquivo se coincidir até a precisão do arquivo.</summary>
    public bool Compativel(DateTime? existente) => existente is { } valor && Precisao switch
    {
        PrecisaoData.Ano => valor.Year == Data.Year,
        PrecisaoData.Mes => valor.Year == Data.Year && valor.Month == Data.Month,
        _ => valor.Date == Data.Date
    };

    public override string ToString() => Precisao switch
    {
        PrecisaoData.Ano => Data.Year.ToString(CultureInfo.InvariantCulture),
        PrecisaoData.Mes => Data.ToString("MM/yyyy", CultureInfo.InvariantCulture),
        _ => Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
    };
}

public sealed record DadosZerado(DataZerado Data, decimal? Horas, int? ConquistasObtidas, int? ConquistasPossiveis);

/// <summary>Converte os textos da planilha em valores, devolvendo mensagens em português quando não consegue.</summary>
public static partial class ValoresZerado
{
    public const int AnoMinimo = 1970;
    public const decimal HorasMaximas = 100_000m;

    private static readonly string[] FormatosDia =
    [
        "d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "yyyy-M-d", "yyyy/M/d",
        "d/M/yyyy H:mm", "d/M/yyyy H:mm:ss", "yyyy-M-d H:mm", "yyyy-M-d H:mm:ss",
        "yyyy-M-dTH:mm", "yyyy-M-dTH:mm:ss", "yyyy-M-dTH:mm:ssZ", "yyyy-M-dTH:mm:ss.fffZ"
    ];

    private static readonly string[] FormatosMes = ["M/yyyy", "M-yyyy", "yyyy-M"];

    public static bool TentarLerData(string? texto, DateTime hoje, out DataZerado data, out string? erro)
    {
        data = default;
        erro = null;
        var valor = texto?.Trim() ?? string.Empty;
        if (valor.Length == 0)
            return false;

        if (valor.Length == 4 && int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var ano))
        {
            data = new DataZerado(new DateTime(ano, 1, 1), PrecisaoData.Ano);
        }
        else if (DateTime.TryParseExact(valor, FormatosDia, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
        {
            data = new DataZerado(dia.Date, PrecisaoData.Dia);
        }
        else if (DateTime.TryParseExact(valor, FormatosMes, CultureInfo.InvariantCulture, DateTimeStyles.None, out var mes))
        {
            data = new DataZerado(new DateTime(mes.Year, mes.Month, 1), PrecisaoData.Mes);
        }
        else
        {
            erro = $"Data \"{valor}\" não reconhecida. Use dd/mm/aaaa, aaaa-mm-dd, mm/aaaa ou só o ano.";
            return false;
        }

        if (data.Data.Year < AnoMinimo)
        {
            erro = $"O ano {data.Data.Year} é anterior a {AnoMinimo}.";
            return false;
        }

        var inicioDoPeriodo = data.Data;
        if (inicioDoPeriodo > hoje.Date)
        {
            erro = $"A data {data} está no futuro.";
            return false;
        }

        return true;
    }

    public static bool TentarLerHoras(string? texto, out decimal? horas, out string? erro)
    {
        horas = null;
        erro = null;
        var valor = (texto ?? string.Empty).Trim().ToLowerInvariant();
        valor = SufixoHoras().Replace(valor, string.Empty).Trim();
        if (valor.Length == 0 || valor is "-" or "—")
            return true;

        var relogio = Relogio().Match(valor);
        if (relogio.Success)
        {
            var minutos = int.Parse(relogio.Groups[2].Value, CultureInfo.InvariantCulture);
            if (minutos >= 60)
            {
                erro = $"Horas \"{texto!.Trim()}\" inválidas: os minutos passam de 59.";
                return false;
            }

            horas = Math.Round(int.Parse(relogio.Groups[1].Value, CultureInfo.InvariantCulture) + minutos / 60m, 2);
            return true;
        }

        if (!TentarLerDecimal(valor, out var numero))
        {
            erro = $"Horas \"{texto!.Trim()}\" não são um número.";
            return false;
        }

        if (numero < 0 || numero > HorasMaximas)
        {
            erro = $"Horas \"{texto!.Trim()}\" fora do intervalo aceito (0 a {HorasMaximas:0}).";
            return false;
        }

        horas = Math.Round(numero, 2, MidpointRounding.AwayFromZero);
        return true;
    }

    /// <summary>
    /// Lê as conquistas. A coluna de obtidas também aceita "12/50" ou "12 de 50".
    /// Obtidas sem o total são descartadas com aviso, pois o GameLife exige o total.
    /// </summary>
    public static bool TentarLerConquistas(
        string? textoObtidas,
        string? textoPossiveis,
        out int? obtidas,
        out int? possiveis,
        out string? erro,
        out string? aviso)
    {
        obtidas = null;
        possiveis = null;
        erro = null;
        aviso = null;
        var valorObtidas = (textoObtidas ?? string.Empty).Trim();
        var valorPossiveis = (textoPossiveis ?? string.Empty).Trim();

        var par = ParConquistas().Match(valorObtidas);
        if (par.Success)
        {
            valorObtidas = par.Groups[1].Value;
            if (valorPossiveis.Length == 0) valorPossiveis = par.Groups[2].Value;
        }

        if (!LerInteiro(valorObtidas, "Conquistas obtidas", out obtidas, out erro) ||
            !LerInteiro(valorPossiveis, "Conquistas possíveis", out possiveis, out erro))
            return false;

        if (obtidas.HasValue && !possiveis.HasValue)
        {
            aviso = "Conquistas obtidas ignoradas: falta o total de conquistas possíveis.";
            obtidas = null;
        }

        if (obtidas > possiveis)
        {
            erro = $"Conquistas obtidas ({obtidas}) maiores que as possíveis ({possiveis}).";
            return false;
        }

        return true;
    }

    private static bool LerInteiro(string valor, string campo, out int? numero, out string? erro)
    {
        numero = null;
        erro = null;
        if (valor.Length == 0 || valor is "-" or "—")
            return true;
        if (!int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var lido))
        {
            erro = $"{campo} \"{valor}\" não é um número inteiro.";
            return false;
        }

        numero = lido;
        return true;
    }

    /// <summary>Aceita "12,5", "12.5" e "1.234,5": o último separador é o decimal.</summary>
    private static bool TentarLerDecimal(string valor, out decimal numero)
    {
        var ultimaVirgula = valor.LastIndexOf(',');
        var ultimoPonto = valor.LastIndexOf('.');
        var decimalSep = ultimaVirgula > ultimoPonto ? ',' : '.';
        var milhar = decimalSep == ',' ? "." : ",";
        var normalizado = valor.Replace(milhar, string.Empty, StringComparison.Ordinal).Replace(decimalSep, '.');
        return decimal.TryParse(normalizado, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out numero);
    }

    public static string Formatar(StatusAcompanhamentoJogo status) => status switch
    {
        StatusAcompanhamentoJogo.Zerado => "Zerado",
        StatusAcompanhamentoJogo.Dropado => "Dropado",
        _ => "Não terminado"
    };

    public static string? FormatarHoras(decimal? horas) =>
        horas is { } valor ? valor.ToString("0.##", CultureInfo.GetCultureInfo("pt-BR")) + " h" : null;

    public static string? FormatarConquistas(int? obtidas, int? possiveis) =>
        obtidas is null && possiveis is null ? null : $"{obtidas?.ToString(CultureInfo.InvariantCulture) ?? "—"}/{possiveis?.ToString(CultureInfo.InvariantCulture) ?? "—"}";

    public static string? FormatarData(DateTime? data) =>
        data?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\s*(h|hr|hrs|hora|horas|hours)$")]
    private static partial Regex SufixoHoras();

    [GeneratedRegex(@"^(\d{1,6}):(\d{2})$")]
    private static partial Regex Relogio();

    [GeneratedRegex(@"^\s*(\d+)\s*(?:/|de|of)\s*(\d+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ParConquistas();
}
