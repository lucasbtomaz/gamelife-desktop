using System.Text;

namespace gamelife_api.Importacao.Zerados;

public sealed record LinhaCsv(int Numero, IReadOnlyList<string> Campos);

public sealed record TabelaCsv(char Delimitador, IReadOnlyList<string> Cabecalho, IReadOnlyList<LinhaCsv> Linhas);

public sealed class ArquivoCsvInvalidoException(string message) : Exception(message);

/// <summary>
/// Lê o CSV exportado de uma planilha (Excel, Google Planilhas, LibreOffice).
/// Aceita ponto e vírgula, vírgula ou tabulação, campos entre aspas com quebras de linha
/// e a linha "sep=;" que o Excel às vezes grava no início.
/// </summary>
public static class LeitorCsv
{
    public const int TamanhoMaximo = 5_000_000;
    public const int LinhasMaximas = 5_000;

    private static readonly char[] DelimitadoresAceitos = [';', ',', '\t'];

    public static TabelaCsv Ler(string? conteudo)
    {
        if (string.IsNullOrWhiteSpace(conteudo))
            throw new ArquivoCsvInvalidoException("O arquivo está vazio.");
        if (conteudo.Length > TamanhoMaximo)
            throw new ArquivoCsvInvalidoException("O arquivo passa de 5 MB. Divida a planilha em arquivos menores.");
        if (conteudo.Contains('\0'))
            throw new ArquivoCsvInvalidoException("O arquivo não parece ser um CSV de texto. Exporte a planilha como CSV.");

        var texto = conteudo.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var linhaInicial = 1;
        char? delimitadorDeclarado = null;

        var primeiraQuebra = texto.IndexOf('\n');
        var primeiraLinha = primeiraQuebra < 0 ? texto : texto[..primeiraQuebra];
        if (primeiraLinha.Trim().Length == 5 && primeiraLinha.Trim().StartsWith("sep=", StringComparison.OrdinalIgnoreCase))
        {
            delimitadorDeclarado = primeiraLinha.Trim()[4];
            texto = primeiraQuebra < 0 ? string.Empty : texto[(primeiraQuebra + 1)..];
            linhaInicial = 2;
        }

        var delimitador = delimitadorDeclarado ?? DetectarDelimitador(texto);
        var registros = Separar(texto, delimitador, linhaInicial);

        var naoVazios = registros.Where(registro => registro.Campos.Any(campo => campo.Trim().Length > 0)).ToList();
        if (naoVazios.Count == 0)
            throw new ArquivoCsvInvalidoException("O arquivo está vazio.");

        var cabecalho = naoVazios[0].Campos.Select(campo => campo.Trim()).ToArray();
        var linhas = naoVazios.Skip(1).ToArray();
        if (linhas.Length == 0)
            throw new ArquivoCsvInvalidoException("O arquivo só tem o cabeçalho. Inclua ao menos um jogo.");
        if (linhas.Length > LinhasMaximas)
            throw new ArquivoCsvInvalidoException($"O arquivo tem {linhas.Length} linhas. O limite é {LinhasMaximas} por importação.");

        return new TabelaCsv(delimitador, cabecalho, linhas);
    }

    /// <summary>Escolhe o separador mais frequente na primeira linha, ignorando o que está entre aspas.</summary>
    private static char DetectarDelimitador(string texto)
    {
        var contagem = DelimitadoresAceitos.ToDictionary(item => item, _ => 0);
        var entreAspas = false;
        foreach (var caractere in texto)
        {
            if (caractere == '"') entreAspas = !entreAspas;
            else if (caractere == '\n' && !entreAspas) break;
            else if (!entreAspas && contagem.ContainsKey(caractere)) contagem[caractere]++;
        }

        var melhor = contagem.OrderByDescending(item => item.Value)
            .ThenBy(item => Array.IndexOf(DelimitadoresAceitos, item.Key))
            .First();
        return melhor.Value > 0 ? melhor.Key : ';';
    }

    private static List<LinhaCsv> Separar(string texto, char delimitador, int linhaInicial)
    {
        var registros = new List<LinhaCsv>();
        var campos = new List<string>();
        var campo = new StringBuilder();
        var entreAspas = false;
        var linhaFisica = linhaInicial;
        var inicioDoRegistro = linhaInicial;
        var inicioDasAspas = linhaInicial;

        for (var indice = 0; indice < texto.Length; indice++)
        {
            var caractere = texto[indice];
            if (entreAspas)
            {
                if (caractere == '"')
                {
                    if (indice + 1 < texto.Length && texto[indice + 1] == '"')
                    {
                        campo.Append('"');
                        indice++;
                    }
                    else
                    {
                        entreAspas = false;
                    }
                }
                else
                {
                    if (caractere == '\n') linhaFisica++;
                    campo.Append(caractere);
                }

                continue;
            }

            if (caractere == '"' && campo.ToString().Trim().Length == 0)
            {
                campo.Clear();
                entreAspas = true;
                inicioDasAspas = linhaFisica;
            }
            else if (caractere == delimitador)
            {
                campos.Add(campo.ToString());
                campo.Clear();
            }
            else if (caractere == '\n')
            {
                campos.Add(campo.ToString());
                campo.Clear();
                registros.Add(new LinhaCsv(inicioDoRegistro, campos));
                campos = [];
                linhaFisica++;
                inicioDoRegistro = linhaFisica;
            }
            else
            {
                campo.Append(caractere);
            }
        }

        if (entreAspas)
            throw new ArquivoCsvInvalidoException($"Há aspas abertas e não fechadas a partir da linha {inicioDasAspas}.");

        if (campo.Length > 0 || campos.Count > 0)
        {
            campos.Add(campo.ToString());
            registros.Add(new LinhaCsv(inicioDoRegistro, campos));
        }

        return registros;
    }
}
