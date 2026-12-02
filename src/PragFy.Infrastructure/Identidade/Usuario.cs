using Microsoft.AspNetCore.Identity;

namespace PragFy.Infrastructure.Identidade;

/// <summary>Conta de acesso (ASP.NET Core Identity). Tabela <c>usuarios</c>.</summary>
public sealed class Usuario : IdentityUser
{
    public string? Nome { get; set; }
    public DateTimeOffset CriadoEm { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Preferência do usuário: com ela desligada, nada do que ele faz chama a IA (só vale se o servidor tiver a chave).</summary>
    public bool IaAtivada { get; set; } = true;

    /// <summary>Preferência do usuário: com ela desligada, os avisos ficam só no app, sem push no celular.</summary>
    public bool NotificacoesAtivadas { get; set; } = true;
}
