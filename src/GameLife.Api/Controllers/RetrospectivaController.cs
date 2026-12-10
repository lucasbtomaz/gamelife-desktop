using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Controllers;

/// <summary>
/// Fonte da retrospectiva anual: só leitura. Junta os acompanhamentos (manuais ou criados
/// pela sincronização) com os dados por conta da Steam, para que a tela saiba em que ano
/// cada jogo foi aberto pela última vez e qual capa exibir.
/// </summary>
[ApiController]
[Route("api/retrospectiva")]
public sealed class RetrospectivaController : ControllerBase
{
    private readonly GameLifeDbContext _contexto;

    public RetrospectivaController(GameLifeDbContext contexto) => _contexto = contexto;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ItemRetrospectivaResponse>>> Obter(CancellationToken cancellationToken)
    {
        var acompanhamentos = await _contexto.AcompanhamentosJogos.AsNoTracking()
            .Include(item => item.Jogo)
            .Include(item => item.Canal)
            .OrderBy(item => item.Jogo.Titulo).ThenBy(item => item.Canal.Nome)
            .ToListAsync(cancellationToken);

        var vinculos = await _contexto.VinculosSteamJogos.AsNoTracking()
            .Select(item => new { item.AppId, item.JogoId })
            .ToListAsync(cancellationToken);
        var dados = await _contexto.DadosContasSteamJogos.AsNoTracking()
            .Select(item => new { item.AppId, item.MinutosJogados, item.UltimaVezJogado, item.CemPorCentoEm })
            .ToListAsync(cancellationToken);
        var dadosPorAppId = dados.ToLookup(item => item.AppId);

        var steamPorJogo = vinculos
            .GroupBy(item => item.JogoId)
            .ToDictionary(grupo => grupo.Key, grupo =>
            {
                var registros = grupo.SelectMany(vinculo => dadosPorAppId[vinculo.AppId]).ToList();
                // A capa vem do AppID mais jogado; sem tempo registrado, do menor AppID.
                var appId = grupo
                    .OrderByDescending(vinculo => dadosPorAppId[vinculo.AppId].Sum(dado => dado.MinutosJogados))
                    .ThenBy(vinculo => vinculo.AppId)
                    .First().AppId;
                return new DadosSteamDoJogo(
                    appId,
                    registros.Count > 0,
                    registros.Max(dado => dado.UltimaVezJogado),
                    registros.Where(dado => dado.CemPorCentoEm is not null).Min(dado => dado.CemPorCentoEm));
            });

        var itens = acompanhamentos.Select(item =>
        {
            steamPorJogo.TryGetValue(item.JogoId, out var steam);
            var ehCanalSteam = ChaveTexto.NormalizarChave(item.Canal.Nome) == "STEAM";
            var sincronizado = ehCanalSteam && steam is { TemDados: true };
            return new ItemRetrospectivaResponse(
                item.Id,
                item.JogoId,
                item.Jogo.Titulo,
                item.Canal.Nome,
                item.Status.ToString(),
                item.IniciadoEm,
                item.DataStatus,
                item.TempoEmHoras,
                item.ConquistasObtidas,
                item.ConquistasPossiveis,
                item.Avaliacao,
                item.Jogo.AnoLancamento,
                steam?.AppId,
                sincronizado ? steam!.UltimaVezJogado : null,
                sincronizado ? steam!.CemPorCentoEm : null,
                sincronizado);
        }).ToList();

        return Ok(itens);
    }

    private sealed record DadosSteamDoJogo(int AppId, bool TemDados, DateTime? UltimaVezJogado, DateTime? CemPorCentoEm);
}
