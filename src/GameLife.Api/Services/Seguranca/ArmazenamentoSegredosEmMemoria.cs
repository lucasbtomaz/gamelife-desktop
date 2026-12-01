using System.Collections.Concurrent;

namespace gamelife_api.Services.Seguranca;

/// <summary>
/// Implementação usada pela API fora do Desktop e pelos testes.
/// Os valores somem quando o processo termina.
/// </summary>
public sealed class ArmazenamentoSegredosEmMemoria : IArmazenamentoSegredos
{
    private readonly ConcurrentDictionary<string, string> _valores = new(StringComparer.Ordinal);

    public Task<string?> ObterAsync(string nome, CancellationToken cancellationToken) =>
        Task.FromResult(_valores.TryGetValue(nome, out var valor) ? valor : null);

    public Task SalvarAsync(string nome, string valor, CancellationToken cancellationToken)
    {
        _valores[nome] = valor;
        return Task.CompletedTask;
    }

    public Task RemoverAsync(string nome, CancellationToken cancellationToken)
    {
        _valores.TryRemove(nome, out _);
        return Task.CompletedTask;
    }
}
