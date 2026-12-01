using gamelife_api.Contracts;
using gamelife_api.Importacao.Zerados;
using Microsoft.AspNetCore.Mvc;

namespace gamelife_api.Controllers;

[ApiController]
[Route("api/importacao-zerados")]
public sealed class ImportacaoZeradosController : ControllerBase
{
    private readonly ImportacaoZeradosService _importacao;

    public ImportacaoZeradosController(ImportacaoZeradosService importacao) => _importacao = importacao;

    /// <summary>Gera a prévia: não grava nada.</summary>
    [HttpPost("analisar")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<AnaliseImportacaoZeradosResponse>> Analisar(
        [FromBody] AnalisarImportacaoZeradosRequest request, CancellationToken cancellationToken) =>
        Ok(await _importacao.AnalisarAsync(request, cancellationToken));

    [HttpPost("importar")]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> Importar([FromBody] ImportarZeradosRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _importacao.ImportarAsync(request, cancellationToken));
        }
        catch (ImportacaoZeradosDesatualizadaException excecao)
        {
            return Conflict(new ProblemDetails { Detail = excecao.Message });
        }
        catch (ImportacaoZeradosException excecao)
        {
            return BadRequest(new ProblemDetails { Detail = excecao.Message });
        }
    }
}
