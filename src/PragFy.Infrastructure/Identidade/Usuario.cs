using Microsoft.AspNetCore.Identity;

namespace PragFy.Infrastructure.Identidade;

/// <summary>Conta de acesso (ASP.NET Core Identity). Tabela <c>usuarios</c>.</summary>
public sealed class Usuario : IdentityUser
{
    public string? Nome { get; set; }
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;
}
