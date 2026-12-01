using System.ComponentModel.DataAnnotations;
using gamelife_api.Context;
using gamelife_api.Models;
using Microsoft.EntityFrameworkCore;

namespace gamelife_api.Tests.Models;

public sealed class AcompanhamentoJogoTests
{
    [Fact]
    public void OfereceOsSeisEstadosDeProgresso()
    {
        Assert.Equal(
            ["NaoTerminado", "Zerado", "Dropado", "Pausado", "Completo100", "NaoIniciado"],
            Enum.GetNames<StatusAcompanhamentoJogo>());
    }

    [Fact]
    public void PreservaOsValoresGravadosNoBancoParaOsEstadosOriginais()
    {
        // O SQLite guarda o status como inteiro; reordenar o enum mudaria o significado dos dados existentes.
        Assert.Equal(0, (int)StatusAcompanhamentoJogo.NaoTerminado);
        Assert.Equal(1, (int)StatusAcompanhamentoJogo.Zerado);
        Assert.Equal(2, (int)StatusAcompanhamentoJogo.Dropado);
        Assert.Equal(3, (int)StatusAcompanhamentoJogo.Pausado);
        Assert.Equal(4, (int)StatusAcompanhamentoJogo.Completo100);
        Assert.Equal(5, (int)StatusAcompanhamentoJogo.NaoIniciado);
    }

    [Fact]
    public void RejeitaAvaliacaoForaDaEscalaDeUmADez()
    {
        var acompanhamento = new AcompanhamentoJogo { JogoId = 1, CanalId = 1, Avaliacao = 11 };
        var resultados = new List<ValidationResult>();

        Validator.TryValidateObject(acompanhamento, new ValidationContext(acompanhamento), resultados, true);

        Assert.Single(resultados);
    }

    [Fact]
    public void RejeitaTempoEConquistasNegativos()
    {
        var acompanhamento = new AcompanhamentoJogo
        {
            JogoId = 1,
            CanalId = 1,
            TempoEmHoras = -1,
            ConquistasPossiveis = -1,
            ConquistasObtidas = -1
        };
        var resultados = new List<ValidationResult>();

        Validator.TryValidateObject(acompanhamento, new ValidationContext(acompanhamento), resultados, true);

        Assert.Equal(3, resultados.Count);
    }

    [Fact]
    public void ConfiguraPosseOpcionalEIndiceUnicoPorJogoECanal()
    {
        var options = new DbContextOptionsBuilder<GameLifeDbContext>()
            .UseInMemoryDatabase($"modelo-{Guid.NewGuid()}")
            .Options;
        using var contexto = new GameLifeDbContext(options);
        var entidade = contexto.Model.FindEntityType(typeof(AcompanhamentoJogo));

        Assert.NotNull(entidade);
        Assert.True(entidade.FindProperty(nameof(AcompanhamentoJogo.PosseJogoId))!.IsNullable);
        var indice = Assert.Single(entidade.GetIndexes(), item => item.IsUnique);
        Assert.Equal(
            [nameof(AcompanhamentoJogo.JogoId), nameof(AcompanhamentoJogo.CanalId)],
            indice.Properties.Select(item => item.Name));
    }
}
