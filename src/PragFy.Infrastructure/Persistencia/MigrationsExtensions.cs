using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace PragFy.Infrastructure.Persistencia;

public static class MigrationsExtensions
{
    /// <summary>
    /// Aplica as migrations pendentes. Usado só no desenvolvimento e nos testes;
    /// em produção as migrations rodam no pipeline de deploy.
    /// </summary>
    public static async Task AplicarMigrationsAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}
