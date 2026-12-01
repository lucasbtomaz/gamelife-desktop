using System.Text.RegularExpressions;
using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Models.Steam;
using gamelife_api.Services.Seguranca;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Integracoes.Steam;

public sealed class SteamContaDuplicadaException()
    : SteamIntegracaoException("Esta conta Steam já está cadastrada.");

/// <summary>Configuração da integração: chave, contas, pendências e detalhe por ficha.</summary>
public sealed partial class ContasSteamService
{
    private readonly GameLifeDbContext _contexto;
    private readonly ISteamWebApiClient _steam;
    private readonly IArmazenamentoSegredos _segredos;

    public ContasSteamService(GameLifeDbContext contexto, ISteamWebApiClient steam, IArmazenamentoSegredos segredos)
    {
        _contexto = contexto;
        _steam = steam;
        _segredos = segredos;
    }

    public async Task<ConfiguracaoSteamResponse> ObterConfiguracaoAsync(CancellationToken cancellationToken)
    {
        var chave = await _segredos.ObterAsync(NomesSegredos.ChaveSteamWebApi, cancellationToken);
        var contas = await _contexto.ContasSteam.AsNoTracking()
            .OrderBy(conta => conta.Id)
            .Select(conta => new ContaSteamResponse(
                conta.Id, conta.SteamId, conta.Apelido, conta.UltimaSincronizacao, conta.Jogos.Count))
            .ToListAsync(cancellationToken);
        var pendencias = await _contexto.PendenciasVinculoSteam
            .CountAsync(item => item.Situacao == SituacaoPendenciaSteam.Pendente, cancellationToken);
        return new ConfiguracaoSteamResponse(!string.IsNullOrWhiteSpace(chave), contas, pendencias);
    }

    public async Task SalvarChaveAsync(string chave, CancellationToken cancellationToken)
    {
        var valor = chave.Trim();
        if (!ChaveValida().IsMatch(valor))
            throw new SteamIntegracaoException("A chave da Steam tem 32 caracteres (letras A-F e números).");
        await _segredos.SalvarAsync(NomesSegredos.ChaveSteamWebApi, valor.ToUpperInvariant(), cancellationToken);
    }

    public Task RemoverChaveAsync(CancellationToken cancellationToken) =>
        _segredos.RemoverAsync(NomesSegredos.ChaveSteamWebApi, cancellationToken);

    public async Task<ContaSteamResponse> CadastrarContaAsync(
        CadastrarContaSteamRequest request, CancellationToken cancellationToken)
    {
        var steamId = await _steam.ResolverSteamIdAsync(request.Perfil, cancellationToken);
        if (await _contexto.ContasSteam.AnyAsync(conta => conta.SteamId == steamId, cancellationToken))
            throw new SteamContaDuplicadaException();

        var apelido = request.Apelido?.Trim();
        if (string.IsNullOrWhiteSpace(apelido))
        {
            try
            {
                apelido = await _steam.ObterNomePerfilAsync(steamId, cancellationToken);
            }
            catch (SteamIntegracaoException)
            {
                apelido = null;
            }
        }

        if (string.IsNullOrWhiteSpace(apelido))
            apelido = $"Conta {await _contexto.ContasSteam.CountAsync(cancellationToken) + 1}";

        var conta = new ContaSteam { SteamId = steamId, Apelido = apelido.Length > 50 ? apelido[..50] : apelido };
        _contexto.ContasSteam.Add(conta);
        await _contexto.SaveChangesAsync(cancellationToken);
        return new ContaSteamResponse(conta.Id, conta.SteamId, conta.Apelido, null, 0);
    }

    /// <summary>Remove a conta e os dados lidos dela. Fichas, posses e desejos continuam no GameLife.</summary>
    public async Task<bool> RemoverContaAsync(int id, CancellationToken cancellationToken)
    {
        var conta = await _contexto.ContasSteam.FindAsync([id], cancellationToken);
        if (conta is null) return false;
        _contexto.ContasSteam.Remove(conta);
        await _contexto.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<PendenciaSteamResponse>> ObterPendenciasAsync(CancellationToken cancellationToken) =>
        await _contexto.PendenciasVinculoSteam.AsNoTracking()
            .Where(item => item.Situacao == SituacaoPendenciaSteam.Pendente)
            .OrderBy(item => item.NomeSteam)
            .Select(item => new PendenciaSteamResponse(
                item.Id,
                item.AppId,
                item.NomeSteam,
                item.Origem == OrigemPendenciaSteam.Biblioteca ? "Biblioteca" : "ListaDesejos",
                item.JogoSugeridoId,
                item.JogoSugerido != null ? item.JogoSugerido.Titulo : null,
                item.CriadaEm))
            .ToListAsync(cancellationToken);

    public async Task<SteamJogoResponse?> ObterJogoAsync(int jogoId, CancellationToken cancellationToken)
    {
        var appIds = await _contexto.VinculosSteamJogos.AsNoTracking()
            .Where(vinculo => vinculo.JogoId == jogoId)
            .Select(vinculo => vinculo.AppId)
            .ToListAsync(cancellationToken);
        if (appIds.Count == 0) return null;

        var dados = await _contexto.DadosContasSteamJogos.AsNoTracking()
            .Where(dado => appIds.Contains(dado.AppId))
            .OrderBy(dado => dado.ContaSteamId).ThenBy(dado => dado.AppId)
            .Select(dado => new SteamJogoContaResponse(
                dado.ContaSteamId,
                dado.ContaSteam.Apelido,
                dado.AppId,
                dado.NomeSteam,
                Math.Round(dado.MinutosJogados / 60m, 1),
                dado.UltimaVezJogado,
                dado.ConquistasObtidas,
                dado.ConquistasPossiveis,
                dado.CemPorCentoEm))
            .ToListAsync(cancellationToken);

        return new SteamJogoResponse(jogoId, Math.Round(dados.Sum(dado => dado.Horas), 1), dados);
    }

    [GeneratedRegex("^[A-Fa-f0-9]{32}$")]
    private static partial Regex ChaveValida();
}
