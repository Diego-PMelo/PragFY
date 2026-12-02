using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using PragFy.Api.Edicoes;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Identidade;

namespace PragFy.Api.Identidade;

/// <summary>
/// Usuário da requisição, a partir do token. Usado pelo filtro por usuário do banco.
/// Em tarefas de segundo plano (sem requisição), o job define o usuário explicitamente.
/// </summary>
public sealed class UsuarioAtual(IHttpContextAccessor http) : IUsuarioAtual
{
    private string? _definidoPelaTarefa;

    public string? Id => _definidoPelaTarefa ?? http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    public void DefinirParaTarefa(string usuarioId) => _definidoPelaTarefa = usuarioId;
}

public sealed record EuResposta(string Id, string Email, string? Nome);
public sealed record AtualizarEuRequisicao(string? Nome);

public static class ContaEndpoints
{
    public static IEndpointRouteBuilder MapConta(this IEndpointRouteBuilder app)
    {
        // /api/auth/register, /login, /refresh, /manage/info... (ASP.NET Core Identity)
        app.MapGroup("/api/auth")
            .WithTags("Autenticação")
            .MapIdentityApi<Usuario>()
            .AddEndpointFilter(RegraDeCadastro.FiltrarCadastroAsync);

        var eu = app.MapGroup("/api/eu").WithTags("Conta").RequireAuthorization();
        eu.MapGet("/", ObterAsync).WithName("ObterEu").WithSummary("Dados da conta logada");
        eu.MapPut("/", AtualizarAsync).WithName("AtualizarEu").WithSummary("Atualiza o nome da conta logada");
        return app;
    }

    private static async Task<Results<Ok<EuResposta>, UnauthorizedHttpResult>> ObterAsync(ClaimsPrincipal principal, UserManager<Usuario> usuarios)
    {
        var u = await usuarios.GetUserAsync(principal);
        return u is null ? TypedResults.Unauthorized() : TypedResults.Ok(new EuResposta(u.Id, u.Email!, u.Nome));
    }

    private static async Task<Results<Ok<EuResposta>, ValidationProblem, UnauthorizedHttpResult>> AtualizarAsync(
        AtualizarEuRequisicao req, ClaimsPrincipal principal, UserManager<Usuario> usuarios)
    {
        var nome = req.Nome?.Trim();
        if (nome is { Length: > 120 })
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["nome"] = ["Use no máximo 120 caracteres."] });

        var u = await usuarios.GetUserAsync(principal);
        if (u is null)
            return TypedResults.Unauthorized();

        u.Nome = string.IsNullOrEmpty(nome) ? null : nome;
        await usuarios.UpdateAsync(u);
        return TypedResults.Ok(new EuResposta(u.Id, u.Email!, u.Nome));
    }
}
