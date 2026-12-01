using gamelife_api.Context;
using gamelife_api.Contracts;
using gamelife_api.Models;
using gamelife_api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Controllers;

[ApiController]
[Route("api/plataformas")]
public sealed class PlataformasController(GameLifeDbContext contexto, ConversaoPlataformasService conversao) : ControllerBase
{
    private static readonly SemaphoreSlim EscritaGate = new(1, 1);

    [HttpGet("catalogo")]
    public CatalogoPlataformasResponse ObterCatalogo() => new(
        Enum.GetValues<Ecossistema>().Select(item => new ItemCatalogoResponse(item.ToString(), item.ToString())).ToArray(),
        PlataformaCatalogo.Lojas.Select(item => new LojaCatalogoResponse(
            item.Codigo, item.Nome, item.Ecossistema?.ToString(), item.PermiteConta, item.PermitePreco)).ToArray(),
        PlataformaCatalogo.Dispositivos.Select(item => new DispositivoCatalogoResponse(
            item.Codigo, item.Nome, item.Ecossistema.ToString())).ToArray());

    [HttpGet("meus-dispositivos")]
    public async Task<IReadOnlyList<string>> ObterMeusDispositivos(CancellationToken cancellationToken) =>
        await ListarMeusDispositivosAsync(cancellationToken);

    [HttpPut("meus-dispositivos/{codigo}")]
    public async Task<ActionResult<IReadOnlyList<string>>> MarcarDispositivo(
        string codigo, MarcarDispositivoRequest request, CancellationToken cancellationToken)
    {
        if (PlataformaCatalogo.ObterDispositivo(codigo) is null)
            return BadRequest(new ProblemDetails { Detail = "Dispositivo fora do catálogo." });

        await EscritaGate.WaitAsync(cancellationToken);
        try
        {
            var existente = await contexto.MeusDispositivos
                .SingleOrDefaultAsync(item => item.DispositivoCodigo == codigo, cancellationToken);
            if (request.Possuo && existente is null)
                contexto.MeusDispositivos.Add(new MeuDispositivo { DispositivoCodigo = codigo });
            else if (!request.Possuo && existente is not null)
                contexto.MeusDispositivos.Remove(existente);
            await contexto.SaveChangesAsync(cancellationToken);
            return Ok(await ListarMeusDispositivosAsync(cancellationToken));
        }
        finally
        {
            EscritaGate.Release();
        }
    }

    [HttpGet("contas")]
    public async Task<IReadOnlyList<ContaLojaResponse>> ObterContas(CancellationToken cancellationToken)
    {
        var contas = await contexto.ContasLojas.AsNoTracking().ToListAsync(cancellationToken);
        var ordemLojas = PlataformaCatalogo.Lojas.Select((item, indice) => (item.Codigo, indice))
            .ToDictionary(item => item.Codigo, item => item.indice);
        return contas
            .OrderBy(item => ordemLojas.GetValueOrDefault(item.LojaCodigo, int.MaxValue))
            .ThenBy(item => item.Id)
            .Select(Projetar)
            .ToArray();
    }

    [HttpPost("contas")]
    public async Task<ActionResult<ContaLojaResponse>> CriarConta(
        SalvarContaLojaRequest request, CancellationToken cancellationToken)
    {
        var loja = PlataformaCatalogo.ObterLoja(request.LojaCodigo?.Trim());
        if (loja is null)
            return BadRequest(new ProblemDetails { Detail = "Loja fora do catálogo." });
        if (!loja.PermiteConta)
            return BadRequest(new ProblemDetails { Detail = $"{loja.Nome} não usa conta de biblioteca." });
        var erro = ValidarApelido(request.Apelido, out var apelido);
        if (erro is not null) return BadRequest(new ProblemDetails { Detail = erro });

        await EscritaGate.WaitAsync(cancellationToken);
        try
        {
            if (await ExisteApelidoAsync(loja.Codigo, apelido, null, cancellationToken))
                return Conflict(new ProblemDetails { Detail = $"Já existe uma conta \"{apelido}\" em {loja.Nome}." });
            var conta = new ContaLoja { LojaCodigo = loja.Codigo, Apelido = apelido };
            contexto.ContasLojas.Add(conta);
            await contexto.SaveChangesAsync(cancellationToken);
            return Created($"/api/plataformas/contas/{conta.Id}", Projetar(conta));
        }
        finally
        {
            EscritaGate.Release();
        }
    }

    [HttpPut("contas/{id:int}")]
    public async Task<ActionResult<ContaLojaResponse>> RenomearConta(
        int id, RenomearContaLojaRequest request, CancellationToken cancellationToken)
    {
        var erro = ValidarApelido(request.Apelido, out var apelido);
        if (erro is not null) return BadRequest(new ProblemDetails { Detail = erro });

        await EscritaGate.WaitAsync(cancellationToken);
        try
        {
            var conta = await contexto.ContasLojas.FindAsync([id], cancellationToken);
            if (conta is null) return NotFound();
            if (await ExisteApelidoAsync(conta.LojaCodigo, apelido, id, cancellationToken))
                return Conflict(new ProblemDetails { Detail = "Já existe uma conta com esse apelido nesta loja." });
            conta.Apelido = apelido;
            await contexto.SaveChangesAsync(cancellationToken);
            return Ok(Projetar(conta));
        }
        finally
        {
            EscritaGate.Release();
        }
    }

    [HttpDelete("contas/{id:int}")]
    public async Task<IActionResult> ExcluirConta(int id, CancellationToken cancellationToken)
    {
        var conta = await contexto.ContasLojas.FindAsync([id], cancellationToken);
        if (conta is null) return NotFound();
        contexto.ContasLojas.Remove(conta);
        await contexto.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpGet("conversao/previa")]
    public Task<IReadOnlyList<PreviaConversaoCanalResponse>> ObterPrevia(CancellationToken cancellationToken) =>
        conversao.GerarPreviaAsync(cancellationToken);

    private async Task<IReadOnlyList<string>> ListarMeusDispositivosAsync(CancellationToken cancellationToken)
    {
        var codigos = await contexto.MeusDispositivos.AsNoTracking()
            .Select(item => item.DispositivoCodigo)
            .ToListAsync(cancellationToken);
        return PlataformaCatalogo.Dispositivos.Select(item => item.Codigo).Where(codigos.Contains).ToArray();
    }

    private async Task<bool> ExisteApelidoAsync(string loja, string apelido, int? ignorarId, CancellationToken cancellationToken)
    {
        var apelidos = await contexto.ContasLojas.AsNoTracking()
            .Where(item => item.LojaCodigo == loja && (!ignorarId.HasValue || item.Id != ignorarId))
            .Select(item => item.Apelido)
            .ToListAsync(cancellationToken);
        return apelidos.Any(item => string.Equals(item, apelido, StringComparison.CurrentCultureIgnoreCase));
    }

    private static string? ValidarApelido(string? valor, out string apelido)
    {
        apelido = (valor ?? string.Empty).Trim();
        if (apelido.Length == 0) return "Informe um apelido para a conta, como Pessoal ou Secundária.";
        if (apelido.Length > 60) return "O apelido deve ter até 60 caracteres.";
        if (apelido.Contains('@')) return "Use um apelido em vez do e-mail da conta. O GameLife não guarda e-mails.";
        return null;
    }

    private static ContaLojaResponse Projetar(ContaLoja conta) => new(
        conta.Id, conta.LojaCodigo, PlataformaCatalogo.ObterLoja(conta.LojaCodigo)?.Nome ?? conta.LojaCodigo, conta.Apelido);
}
