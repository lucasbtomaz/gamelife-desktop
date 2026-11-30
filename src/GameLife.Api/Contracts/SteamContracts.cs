using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Contracts;

public sealed record ConfiguracaoSteamResponse(
    bool ChaveConfigurada,
    IReadOnlyList<ContaSteamResponse> Contas,
    int PendenciasAbertas);

public sealed record ContaSteamResponse(
    int Id,
    string SteamId,
    string Apelido,
    DateTime? UltimaSincronizacao,
    int JogosNaBiblioteca);

public sealed record SalvarChaveSteamRequest([Required, MinLength(16), MaxLength(64)] string Chave);

public sealed record CadastrarContaSteamRequest(
    [Required, MaxLength(200)] string Perfil,
    [MaxLength(50)] string? Apelido);

public sealed record ResultadoContaSteamResponse(
    int ContaId,
    string Apelido,
    int JogosNaBiblioteca,
    int DesejosNaSteam,
    string? Erro);

public sealed record ResultadoSincronizacaoSteamResponse(
    IReadOnlyList<ResultadoContaSteamResponse> Contas,
    int JogosCriados,
    int VinculosAutomaticos,
    int PendenciasCriadas,
    int PossesCriadas,
    int DesejosAdicionados,
    int ConquistasLidas,
    int JogosCompletados,
    int Falhas,
    DateTime ConcluidaEm);

public sealed record PendenciaSteamResponse(
    int Id,
    int AppId,
    string NomeSteam,
    string Origem,
    int? JogoSugeridoId,
    string? JogoSugeridoTitulo,
    DateTime CriadaEm);

public sealed record VincularPendenciaSteamRequest([Range(1, int.MaxValue)] int JogoId);

public sealed record SteamJogoResponse(
    int JogoId,
    decimal TempoTotalHoras,
    IReadOnlyList<SteamJogoContaResponse> Contas);

public sealed record SteamJogoContaResponse(
    int ContaId,
    string Apelido,
    int AppId,
    string? NomeSteam,
    decimal Horas,
    DateTime? UltimaVezJogado,
    int? ConquistasObtidas,
    int? ConquistasPossiveis,
    DateTime? CemPorCentoEm);
