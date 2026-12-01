using System.Net;
using System.Text;
using gamelife_api.Context;
using gamelife_api.Integracoes.Steam;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Tests.Steam;

/// <summary>Responde às chamadas HTTP como a Steam, sem rede.</summary>
public sealed class SteamHttpFalso : HttpMessageHandler
{
    private readonly List<(string Trecho, HttpStatusCode Status, string Corpo)> _respostas = [];
    public List<Uri> Requisicoes { get; } = [];

    public SteamHttpFalso Responder(string trechoDaUrl, string corpoJson, HttpStatusCode status = HttpStatusCode.OK)
    {
        _respostas.Add((trechoDaUrl, status, corpoJson));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requisicoes.Add(request.RequestUri!);
        var url = request.RequestUri!.ToString();
        var resposta = _respostas.LastOrDefault(item => url.Contains(item.Trecho, StringComparison.Ordinal));
        if (resposta.Corpo is null)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

        return Task.FromResult(new HttpResponseMessage(resposta.Status)
        {
            Content = new StringContent(resposta.Corpo, Encoding.UTF8, "application/json")
        });
    }
}

/// <summary>Cliente Steam em memória para testar a sincronização sem HTTP.</summary>
public sealed class SteamClienteFalso : ISteamWebApiClient
{
    public Dictionary<string, List<JogoSteam>> Bibliotecas { get; } = [];
    public Dictionary<(string SteamId, int AppId), ConquistasSteam?> Conquistas { get; } = [];
    public Dictionary<string, List<int>> Desejos { get; } = [];
    public Dictionary<int, string> NomesApps { get; } = [];
    public HashSet<string> ContasComFalha { get; } = [];
    public List<(string SteamId, int AppId)> ConquistasConsultadas { get; } = [];

    public SteamClienteFalso Biblioteca(string steamId, params JogoSteam[] jogos)
    {
        Bibliotecas[steamId] = [.. jogos];
        return this;
    }

    /// <summary>Quando definido, a leitura da biblioteca avisa que começou e espera ser liberada.</summary>
    public TaskCompletionSource? Iniciou { get; set; }
    public TaskCompletionSource? Liberar { get; set; }

    public async Task<IReadOnlyList<JogoSteam>> ObterBibliotecaAsync(string steamId, CancellationToken cancellationToken)
    {
        Iniciou?.TrySetResult();
        if (Liberar is not null) await Liberar.Task.WaitAsync(cancellationToken);
        if (ContasComFalha.Contains(steamId)) throw new SteamPerfilPrivadoException(steamId);
        return Bibliotecas.GetValueOrDefault(steamId) ?? [];
    }

    public Task<ConquistasSteam?> ObterConquistasAsync(string steamId, int appId, CancellationToken cancellationToken)
    {
        ConquistasConsultadas.Add((steamId, appId));
        return Task.FromResult(Conquistas.GetValueOrDefault((steamId, appId)));
    }

    public Task<IReadOnlyList<int>> ObterListaDesejosAsync(string steamId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<int>>(Desejos.GetValueOrDefault(steamId) ?? []);

    public Task<string?> ObterNomeAppAsync(int appId, CancellationToken cancellationToken) =>
        Task.FromResult(NomesApps.GetValueOrDefault(appId));

    public Task<string> ResolverSteamIdAsync(string entrada, CancellationToken cancellationToken) =>
        Task.FromResult(entrada.Trim());

    public Task<string?> ObterNomePerfilAsync(string steamId, CancellationToken cancellationToken) =>
        Task.FromResult<string?>("Perfil " + steamId[^2..]);
}

/// <summary>Banco SQLite em memória, com o mesmo provedor do desktop.</summary>
public sealed class BancoSqliteEmMemoria : IDisposable
{
    private readonly SqliteConnection _conexao = new("DataSource=:memory:");

    public BancoSqliteEmMemoria()
    {
        _conexao.Open();
        using var contexto = NovoContexto();
        contexto.Database.EnsureCreated();
    }

    public GameLifeDbContext NovoContexto() =>
        new(new DbContextOptionsBuilder<GameLifeDbContext>().UseSqlite(_conexao).Options);

    public void Dispose() => _conexao.Dispose();
}
