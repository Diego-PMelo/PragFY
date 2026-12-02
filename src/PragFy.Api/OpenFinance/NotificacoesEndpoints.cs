using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.OpenFinance;

public sealed record NotificacaoResposta(Guid Id, string Tipo, string Titulo, string Texto, string? Link, DateTimeOffset CriadaEm, bool Lida);

/// <summary>
/// Avisos dentro do app ("A classificar", autorização vencendo, conexão com problema, análise do mês).
/// O app mostra estes avisos na tela inicial, e o <see cref="Notificacoes.EnvioDePushJob"/> leva os novos para o celular.
/// </summary>
public static class NotificacoesEndpoints
{
    public static IEndpointRouteBuilder MapNotificacoes(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/notificacoes").WithTags("Notificações").RequireAuthorization();
        g.MapGet("/", ListarAsync).WithName("ListarNotificacoes").WithSummary("Últimos 30 avisos, os não lidos primeiro");
        g.MapPost("/{id:guid}/lida", MarcarLidaAsync).WithName("MarcarNotificacaoLida");
        return app;
    }

    private static async Task<List<NotificacaoResposta>> ListarAsync(PragFyDbContext db, CancellationToken ct) =>
        await db.Notificacoes.AsNoTracking()
            .OrderBy(n => n.LidaEm != null).ThenByDescending(n => n.CriadaEm)
            .Take(30)
            .Select(n => new NotificacaoResposta(n.Id, n.Tipo, n.Titulo, n.Texto, n.Link, n.CriadaEm, n.LidaEm != null))
            .ToListAsync(ct);

    private static async Task<Results<NoContent, NotFound>> MarcarLidaAsync(Guid id, PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var n = await db.Notificacoes.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (n is null) return TypedResults.NotFound();
        n.MarcarLida(relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
