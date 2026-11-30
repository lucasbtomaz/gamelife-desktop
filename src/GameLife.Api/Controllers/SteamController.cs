using gamelife_api.Contracts;
using gamelife_api.Integracoes.Steam;
using Microsoft.AspNetCore.Mvc;

namespace gamelife_api.Controllers;

[ApiController]
[Route("api/steam")]
public sealed class SteamController : ControllerBase
{
    private readonly ContasSteamService _contas;
    private readonly SincronizacaoSteamService _sincronizacao;

    public SteamController(ContasSteamService contas, SincronizacaoSteamService sincronizacao)
    {
        _contas = contas;
        _sincronizacao = sincronizacao;
    }

    [HttpGet("configuracao")]
    public async Task<ActionResult<ConfiguracaoSteamResponse>> ObterConfiguracao(CancellationToken cancellationToken) =>
        Ok(await _contas.ObterConfiguracaoAsync(cancellationToken));

    [HttpPut("chave")]
    public Task<IActionResult> SalvarChave([FromBody] SalvarChaveSteamRequest request, CancellationToken cancellationToken) =>
        Executar(async () =>
        {
            await _contas.SalvarChaveAsync(request.Chave, cancellationToken);
            return NoContent();
        });

    [HttpDelete("chave")]
    public async Task<IActionResult> RemoverChave(CancellationToken cancellationToken)
    {
        await _contas.RemoverChaveAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("contas")]
    public Task<IActionResult> CadastrarConta([FromBody] CadastrarContaSteamRequest request, CancellationToken cancellationToken) =>
        Executar(async () =>
        {
            var conta = await _contas.CadastrarContaAsync(request, cancellationToken);
            return Created($"/api/steam/contas/{conta.Id}", conta);
        });

    [HttpDelete("contas/{id:int}")]
    public async Task<IActionResult> RemoverConta(int id, CancellationToken cancellationToken) =>
        await _contas.RemoverContaAsync(id, cancellationToken) ? NoContent() : NotFound();

    [HttpPost("sincronizar")]
    public Task<IActionResult> Sincronizar(CancellationToken cancellationToken) =>
        Executar(async () => Ok(await _sincronizacao.SincronizarAsync(cancellationToken)));

    [HttpGet("pendencias")]
    public async Task<ActionResult<IReadOnlyList<PendenciaSteamResponse>>> ObterPendencias(CancellationToken cancellationToken) =>
        Ok(await _contas.ObterPendenciasAsync(cancellationToken));

    [HttpPost("pendencias/{id:int}/vincular")]
    public Task<IActionResult> VincularPendencia(int id, [FromBody] VincularPendenciaSteamRequest request, CancellationToken cancellationToken) =>
        Executar(async () =>
        {
            await _sincronizacao.VincularPendenciaAsync(id, request.JogoId, cancellationToken);
            return NoContent();
        });

    [HttpPost("pendencias/{id:int}/criar-jogo")]
    public Task<IActionResult> CriarJogoDaPendencia(int id, CancellationToken cancellationToken) =>
        Executar(async () => Ok(new { jogoId = await _sincronizacao.CriarJogoDaPendenciaAsync(id, cancellationToken) }));

    [HttpPost("pendencias/{id:int}/ignorar")]
    public Task<IActionResult> IgnorarPendencia(int id, CancellationToken cancellationToken) =>
        Executar(async () =>
        {
            await _sincronizacao.IgnorarPendenciaAsync(id, cancellationToken);
            return NoContent();
        });

    [HttpGet("jogos/{jogoId:int}")]
    public async Task<ActionResult<SteamJogoResponse>> ObterJogo(int jogoId, CancellationToken cancellationToken)
    {
        var jogo = await _contas.ObterJogoAsync(jogoId, cancellationToken);
        return jogo is null ? NotFound() : Ok(jogo);
    }

    private async Task<IActionResult> Executar(Func<Task<IActionResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (SteamContaDuplicadaException excecao)
        {
            return Conflict(new ProblemDetails { Detail = excecao.Message });
        }
        catch (KeyNotFoundException excecao)
        {
            return NotFound(new ProblemDetails { Detail = excecao.Message });
        }
        catch (SteamIntegracaoException excecao)
        {
            return BadRequest(new ProblemDetails { Detail = excecao.Message });
        }
    }
}
