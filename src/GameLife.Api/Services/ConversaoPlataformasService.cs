using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Models;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Services;

// Sugere como cada plataforma antiga (Canal) se divide em loja, conta e dispositivo.
// Apenas lê o banco: nenhuma escrita acontece aqui.
public sealed class ConversaoPlataformasService(GameLifeDbContext contexto)
{
    public const string UsoPosseDigital = "PosseDigital";
    public const string UsoMidiaFisica = "MidiaFisica";
    public const string UsoAcompanhamento = "Acompanhamento";
    public const string UsoPreco = "Preco";

    public async Task<IReadOnlyList<PreviaConversaoCanalResponse>> GerarPreviaAsync(CancellationToken cancellationToken)
    {
        var canais = await contexto.Canais.AsNoTracking().OrderBy(item => item.Nome).ToListAsync(cancellationToken);
        var posses = await contexto.PossesJogos.AsNoTracking()
            .Select(item => new { item.CanalId, item.CompraDigital, item.MidiaFisica, item.PorAssinatura, item.ResgatadoDeAssinatura })
            .ToListAsync(cancellationToken);
        var acompanhamentos = await contexto.AcompanhamentosJogos.AsNoTracking()
            .GroupBy(item => item.CanalId)
            .Select(grupo => new { CanalId = grupo.Key, Total = grupo.Count() })
            .ToDictionaryAsync(item => item.CanalId, item => item.Total, cancellationToken);
        var precos = await contexto.RegistrosPrecos.AsNoTracking()
            .GroupBy(item => item.CanalId)
            .Select(grupo => new { CanalId = grupo.Key, Total = grupo.Count() })
            .ToDictionaryAsync(item => item.CanalId, item => item.Total, cancellationToken);
        var contas = await contexto.ContasLojas.AsNoTracking().OrderBy(item => item.Id).ToListAsync(cancellationToken);
        var meusDispositivos = (await contexto.MeusDispositivos.AsNoTracking()
            .Select(item => item.DispositivoCodigo)
            .ToListAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);

        var previa = new List<PreviaConversaoCanalResponse>();
        foreach (var canal in canais)
        {
            var classificacao = PlataformaCatalogo.Classificar(canal.Nome);
            var possesDoCanal = posses.Where(item => item.CanalId == canal.Id).ToList();
            var digitais = possesDoCanal.Count(item => item.CompraDigital || item.PorAssinatura || item.ResgatadoDeAssinatura);
            var fisicas = possesDoCanal.Count(item => item.MidiaFisica);
            var destinos = new List<DestinoConversaoResponse>();

            if (digitais > 0)
                destinos.Add(SugerirPosseDigital(classificacao, digitais, contas));
            if (fisicas > 0)
                destinos.Add(SugerirDispositivo(UsoMidiaFisica, classificacao, fisicas, meusDispositivos, usarPcParaLojaDePc: false));
            if (acompanhamentos.TryGetValue(canal.Id, out var totalAcompanhamentos))
                destinos.Add(SugerirDispositivo(UsoAcompanhamento, classificacao, totalAcompanhamentos, meusDispositivos, usarPcParaLojaDePc: true));
            if (precos.TryGetValue(canal.Id, out var totalPrecos))
                destinos.Add(SugerirPreco(classificacao, totalPrecos));

            previa.Add(new PreviaConversaoCanalResponse(canal.Id, canal.Nome, classificacao.Tipo.ToString(), destinos));
        }

        return previa;
    }

    private static DestinoConversaoResponse SugerirPosseDigital(
        ClassificacaoPlataforma classificacao, int quantidade, IReadOnlyList<ContaLoja> contas)
    {
        var dispositivo = classificacao.Dispositivos.Count == 1 ? classificacao.Dispositivos[0] : null;
        var loja = classificacao.LojaCodigo is not null
            ? PlataformaCatalogo.ObterLoja(classificacao.LojaCodigo)
            : EcossistemaDos(classificacao.Dispositivos) is { } ecossistema
                ? PlataformaCatalogo.LojaDoEcossistema(ecossistema)
                : null;

        if (loja is null)
            return Decidir(UsoPosseDigital, quantidade, null, dispositivo, [], [], "Escolha em qual loja esses jogos foram comprados.");
        if (!loja.PermiteConta)
            return Decidir(UsoPosseDigital, quantidade, loja.Codigo, dispositivo, [], [], $"{loja.Nome} vende chaves: escolha a loja onde elas foram ativadas.");

        var contasDaLoja = contas.Where(item => item.LojaCodigo == loja.Codigo).Select(item => item.Id).ToArray();
        return contasDaLoja.Length switch
        {
            0 => Decidir(UsoPosseDigital, quantidade, loja.Codigo, dispositivo, [], [], $"Cadastre sua conta em {loja.Nome}."),
            1 => new(UsoPosseDigital, quantidade, loja.Codigo, contasDaLoja[0], dispositivo, contasDaLoja, [], false, null),
            _ => Decidir(UsoPosseDigital, quantidade, loja.Codigo, dispositivo, contasDaLoja, [], "Escolha em qual das suas contas esses jogos estão.")
        };
    }

    private static DestinoConversaoResponse SugerirDispositivo(
        string uso,
        ClassificacaoPlataforma classificacao,
        int quantidade,
        IReadOnlySet<string> meusDispositivos,
        bool usarPcParaLojaDePc)
    {
        IReadOnlyList<string> candidatos = classificacao.Dispositivos;
        if (classificacao.Tipo == TipoPlataforma.Loja)
        {
            var loja = PlataformaCatalogo.ObterLoja(classificacao.LojaCodigo)!;
            if (loja.Ecossistema == Ecossistema.PC && usarPcParaLojaDePc)
                return new(uso, quantidade, null, null, "pc", [], ["pc"], false, null);
            candidatos = loja.Ecossistema is { } ecossistema && ecossistema != Ecossistema.PC
                ? PlataformaCatalogo.Dispositivos.Where(item => item.Ecossistema == ecossistema).Select(item => item.Codigo).ToArray()
                : [];
        }

        if (candidatos.Count == 1)
            return new(uso, quantidade, null, null, candidatos[0], [], candidatos, false, null);

        var possuidos = candidatos.Where(meusDispositivos.Contains).ToArray();
        if (possuidos.Length == 1)
            return new(uso, quantidade, null, null, possuidos[0], [], candidatos, false, null);

        var opcoes = possuidos.Length > 1 ? possuidos : candidatos.ToArray();
        var motivo = uso == UsoMidiaFisica
            ? "Escolha de qual console são esses discos ou cartuchos."
            : "Escolha em qual console esses jogos foram jogados.";
        return Decidir(uso, quantidade, null, null, [], opcoes, motivo);
    }

    private static DestinoConversaoResponse SugerirPreco(ClassificacaoPlataforma classificacao, int quantidade)
    {
        var loja = classificacao.LojaCodigo is not null
            ? PlataformaCatalogo.ObterLoja(classificacao.LojaCodigo)
            : EcossistemaDos(classificacao.Dispositivos) is { } ecossistema
                ? PlataformaCatalogo.LojaDoEcossistema(ecossistema)
                : null;
        return loja is null
            ? Decidir(UsoPreco, quantidade, null, null, [], [], "Loja fora do catálogo: escolha a loja correspondente.")
            : new(UsoPreco, quantidade, loja.Codigo, null, null, [], [], false, null);
    }

    private static Ecossistema? EcossistemaDos(IReadOnlyList<string> dispositivos)
    {
        var ecossistemas = dispositivos
            .Select(codigo => PlataformaCatalogo.ObterDispositivo(codigo)?.Ecossistema)
            .Distinct()
            .ToArray();
        return ecossistemas.Length == 1 ? ecossistemas[0] : null;
    }

    private static DestinoConversaoResponse Decidir(
        string uso, int quantidade, string? loja, string? dispositivo,
        IReadOnlyList<int> opcoesConta, IReadOnlyList<string> opcoesDispositivo, string motivo) =>
        new(uso, quantidade, loja, null, dispositivo, opcoesConta, opcoesDispositivo, true, motivo);
}
