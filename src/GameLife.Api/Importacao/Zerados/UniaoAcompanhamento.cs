using gamelife_api.Models;

namespace gamelife_api.Importacao.Zerados;

public enum CampoAcompanhamento
{
    Status,
    DataStatus,
    TempoEmHoras,
    Conquistas
}

/// <summary>Estado atual do acompanhamento de um jogo em uma plataforma.</summary>
public sealed record EstadoAcompanhamento(
    StatusAcompanhamentoJogo Status,
    DateTime? DataStatus,
    decimal? TempoEmHoras,
    int? ConquistasObtidas,
    int? ConquistasPossiveis)
{
    public static EstadoAcompanhamento De(AcompanhamentoJogo item) =>
        new(item.Status, item.DataStatus, item.TempoEmHoras, item.ConquistasObtidas, item.ConquistasPossiveis);
}

/// <summary>
/// Uma diferença entre o que está gravado e o arquivo.
/// Conflito = o campo já está preenchido com outro valor e só muda se a pessoa pedir.
/// </summary>
public sealed record MudancaCampo(CampoAcompanhamento Campo, string? Atual, string? Arquivo, bool Conflito)
{
    public string Rotulo => Campo switch
    {
        CampoAcompanhamento.Status => "Status",
        CampoAcompanhamento.DataStatus => "Data em que zerou",
        CampoAcompanhamento.TempoEmHoras => "Horas",
        _ => "Conquistas"
    };
}

/// <summary>
/// Regras para unir uma linha do arquivo a um acompanhamento existente.
/// Campos vazios são preenchidos; campos preenchidos com outro valor viram conflito
/// e são mantidos, a não ser que a pessoa marque "substituir divergentes".
/// "Não terminado" vira "Zerado" (é o objetivo da importação), e a data acompanha o status.
/// </summary>
public static class UniaoAcompanhamento
{
    public static IReadOnlyList<MudancaCampo> Planejar(EstadoAcompanhamento? atual, DadosZerado arquivo)
    {
        var dataArquivo = arquivo.Data.ToString();
        var conquistasArquivo = ValoresZerado.FormatarConquistas(arquivo.ConquistasObtidas, arquivo.ConquistasPossiveis);
        var mudancas = new List<MudancaCampo>();

        if (atual is null)
        {
            mudancas.Add(new(CampoAcompanhamento.Status, null, "Zerado", false));
            mudancas.Add(new(CampoAcompanhamento.DataStatus, null, dataArquivo, false));
            if (arquivo.Horas.HasValue)
                mudancas.Add(new(CampoAcompanhamento.TempoEmHoras, null, ValoresZerado.FormatarHoras(arquivo.Horas), false));
            if (arquivo.ConquistasPossiveis.HasValue)
                mudancas.Add(new(CampoAcompanhamento.Conquistas, null, conquistasArquivo, false));
            return mudancas;
        }

        var statusAtual = ValoresZerado.Formatar(atual.Status);
        var dataAtual = ValoresZerado.FormatarData(atual.DataStatus);
        switch (atual.Status)
        {
            case StatusAcompanhamentoJogo.NaoTerminado:
                mudancas.Add(new(CampoAcompanhamento.Status, statusAtual, "Zerado", false));
                // A data gravada era do status anterior; passa a ser a data em que zerou.
                if (!arquivo.Data.Compativel(atual.DataStatus))
                    mudancas.Add(new(CampoAcompanhamento.DataStatus, dataAtual, dataArquivo, false));
                break;

            case StatusAcompanhamentoJogo.Dropado:
                mudancas.Add(new(CampoAcompanhamento.Status, statusAtual, "Zerado", true));
                if (!arquivo.Data.Compativel(atual.DataStatus))
                    mudancas.Add(new(CampoAcompanhamento.DataStatus, dataAtual, dataArquivo, true));
                break;

            default:
                if (atual.DataStatus is null)
                    mudancas.Add(new(CampoAcompanhamento.DataStatus, null, dataArquivo, false));
                else if (!arquivo.Data.Compativel(atual.DataStatus))
                    mudancas.Add(new(CampoAcompanhamento.DataStatus, dataAtual, dataArquivo, true));
                break;
        }

        if (arquivo.Horas.HasValue && atual.TempoEmHoras != arquivo.Horas)
        {
            mudancas.Add(new(CampoAcompanhamento.TempoEmHoras,
                ValoresZerado.FormatarHoras(atual.TempoEmHoras),
                ValoresZerado.FormatarHoras(arquivo.Horas),
                atual.TempoEmHoras.HasValue));
        }

        if (arquivo.ConquistasPossiveis.HasValue)
        {
            var conquistasAtuais = ValoresZerado.FormatarConquistas(atual.ConquistasObtidas, atual.ConquistasPossiveis);
            var vazio = atual.ConquistasObtidas is null && atual.ConquistasPossiveis is null;
            var mesmoTotal = atual.ConquistasPossiveis == arquivo.ConquistasPossiveis;
            if (vazio || (mesmoTotal && atual.ConquistasObtidas is null && arquivo.ConquistasObtidas.HasValue))
                mudancas.Add(new(CampoAcompanhamento.Conquistas, conquistasAtuais, conquistasArquivo, false));
            else if (!mesmoTotal || (arquivo.ConquistasObtidas.HasValue && atual.ConquistasObtidas != arquivo.ConquistasObtidas))
                mudancas.Add(new(CampoAcompanhamento.Conquistas, conquistasAtuais, conquistasArquivo, true));
        }

        return mudancas;
    }

    /// <summary>Aplica no acompanhamento as mudanças planejadas. Conflitos só entram com <paramref name="substituirDivergentes"/>.</summary>
    public static void Aplicar(AcompanhamentoJogo acompanhamento, bool novo, DadosZerado arquivo, bool substituirDivergentes)
    {
        var mudancas = Planejar(novo ? null : EstadoAcompanhamento.De(acompanhamento), arquivo);
        foreach (var mudanca in mudancas.Where(item => !item.Conflito || substituirDivergentes))
        {
            switch (mudanca.Campo)
            {
                case CampoAcompanhamento.Status:
                    acompanhamento.Status = StatusAcompanhamentoJogo.Zerado;
                    break;
                case CampoAcompanhamento.DataStatus:
                    acompanhamento.DataStatus = arquivo.Data.Data;
                    break;
                case CampoAcompanhamento.TempoEmHoras:
                    acompanhamento.TempoEmHoras = arquivo.Horas;
                    break;
                case CampoAcompanhamento.Conquistas:
                    var mantemObtidas = arquivo.ConquistasObtidas is null &&
                                        acompanhamento.ConquistasPossiveis == arquivo.ConquistasPossiveis;
                    acompanhamento.ConquistasPossiveis = arquivo.ConquistasPossiveis;
                    if (!mantemObtidas) acompanhamento.ConquistasObtidas = arquivo.ConquistasObtidas;
                    break;
            }
        }
    }
}
