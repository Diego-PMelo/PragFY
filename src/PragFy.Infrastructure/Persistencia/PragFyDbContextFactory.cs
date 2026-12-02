using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PragFy.Domain.Usuarios;

namespace PragFy.Infrastructure.Persistencia;

/// <summary>
/// Usada só pelo `dotnet ef` para gerar migrations. Gerar uma migration não conecta ao banco,
/// então a string de conexão aqui é apenas um marcador; a real vem do Aspire ou do Key Vault.
/// </summary>
public sealed class PragFyDbContextFactory : IDesignTimeDbContextFactory<PragFyDbContext>
{
    public PragFyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PragFyDbContext>()
            .UseNpgsql("Host=localhost;Database=pragfydb")
            .Options;
        return new PragFyDbContext(options, new SemUsuario());
    }

    private sealed class SemUsuario : IUsuarioAtual
    {
        public string? Id => null;
    }
}
