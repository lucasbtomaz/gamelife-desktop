using System.ComponentModel.DataAnnotations;

namespace gamelife_api.Models;

// Conta do usuário numa loja. Guarda só um apelido ("Pessoal", "Secundária"):
// e-mail, login e tokens nunca são armazenados.
public sealed class ContaLoja
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string LojaCodigo { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Apelido { get; set; } = string.Empty;

    public DateTime CriadaEm { get; set; } = DateTime.UtcNow;
}

public sealed class MeuDispositivo
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string DispositivoCodigo { get; set; } = string.Empty;

    public DateTime AdicionadoEm { get; set; } = DateTime.UtcNow;
}
