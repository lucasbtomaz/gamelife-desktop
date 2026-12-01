namespace gamelife_api.Integracoes.Steam;

/// <summary>
/// Garante uma sincronização da Steam por vez, mesmo se o botão for clicado duas vezes.
/// É registrada como singleton: uma trava por aplicação. Não usar campo estático,
/// pois ele seria compartilhado por todas as instâncias do processo (inclusive testes em paralelo).
/// </summary>
public sealed class TravaSincronizacaoSteam
{
    private readonly SemaphoreSlim _semaforo = new(1, 1);

    public Task<bool> TentarEntrarAsync(CancellationToken cancellationToken) =>
        _semaforo.WaitAsync(TimeSpan.Zero, cancellationToken);

    public void Sair() => _semaforo.Release();
}
