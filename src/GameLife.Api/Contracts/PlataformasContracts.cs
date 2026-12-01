namespace gamelife_api.Contracts;

public sealed record ItemCatalogoResponse(string Codigo, string Nome);

public sealed record LojaCatalogoResponse(string Codigo, string Nome, string? Ecossistema, bool PermiteConta, bool PermitePreco);

public sealed record DispositivoCatalogoResponse(string Codigo, string Nome, string Ecossistema);

public sealed record CatalogoPlataformasResponse(
    IReadOnlyList<ItemCatalogoResponse> Ecossistemas,
    IReadOnlyList<LojaCatalogoResponse> Lojas,
    IReadOnlyList<DispositivoCatalogoResponse> Dispositivos);

public sealed record MarcarDispositivoRequest(bool Possuo);

public sealed record SalvarContaLojaRequest(string? LojaCodigo, string? Apelido);

public sealed record RenomearContaLojaRequest(string? Apelido);

public sealed record ContaLojaResponse(int Id, string LojaCodigo, string LojaNome, string Apelido);

public sealed record DestinoConversaoResponse(
    string Uso,
    int Quantidade,
    string? LojaCodigo,
    int? ContaId,
    string? DispositivoCodigo,
    IReadOnlyList<int> OpcoesConta,
    IReadOnlyList<string> OpcoesDispositivo,
    bool DecisaoNecessaria,
    string? Motivo);

public sealed record PreviaConversaoCanalResponse(
    int CanalId,
    string Canal,
    string Classificacao,
    IReadOnlyList<DestinoConversaoResponse> Destinos);
