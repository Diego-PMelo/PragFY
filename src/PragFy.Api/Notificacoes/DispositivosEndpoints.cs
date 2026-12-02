using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PragFy.Api.Identidade;
using PragFy.Domain.Push;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Notificacoes;

public sealed record RegistrarDispositivoRequisicao(string Token, string Plataforma);
public sealed record RemoverDispositivoRequisicao(string Token);

/// <summary>Celulares que recebem push. O app registra o token do Expo ao entrar e o remove ao sair.</summary>
public static class DispositivosEndpoints
{
    public static IEndpointRouteBuilder MapDispositivos(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/dispositivos").WithTags("Notificações").RequireAuthorization();
        g.MapPut("/", RegistrarAsync).WithName("RegistrarDispositivo").WithSummary("Registra (ou confirma) o celular para receber push");
        g.MapPost("/remover", RemoverAsync).WithName("RemoverDispositivo").WithSummary("Para de mandar push para este celular (ao sair da conta)");
        return app;
    }

    private static async Task<Results<NoContent, ValidationProblem>> RegistrarAsync(
        RegistrarDispositivoRequisicao req, PragFyDbContext db, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var erros = new Dictionary<string, string[]>();
        if (!Dispositivo.TokenValido(req.Token)) erros["token"] = ["Token de push inválido."];
        if (!Dispositivo.PlataformaValida(req.Plataforma)) erros["plataforma"] = ["Use android ou ios."];
        if (erros.Count > 0) return TypedResults.ValidationProblem(erros);

        var agora = relogio.GetUtcNow();
        // O token é do celular: se outra conta o usava, ele passa para a conta que acabou de entrar
        var existente = await db.Dispositivos.IgnoreQueryFilters().SingleOrDefaultAsync(d => d.Token == req.Token, ct);
        if (existente is null)
            db.Dispositivos.Add(Dispositivo.Registrar(usuario.Id!, req.Token, req.Plataforma, agora));
        else
            existente.Confirmar(usuario.Id!, req.Plataforma, agora);

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoverAsync(RemoverDispositivoRequisicao req, PragFyDbContext db, CancellationToken ct)
    {
        // Só apaga se for da conta logada (o filtro por usuário garante)
        await db.Dispositivos.Where(d => d.Token == req.Token).ExecuteDeleteAsync(ct);
        return TypedResults.NoContent();
    }
}
