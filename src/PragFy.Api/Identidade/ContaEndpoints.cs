using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using PragFy.Api.Edicoes;
using PragFy.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Identidade;
using PragFy.Infrastructure.Persistencia;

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

public sealed record EuResposta(string Id, string Email, string? Nome, Preferencias Preferencias)
{
    public static EuResposta De(Usuario u) => new(u.Id, u.Email!, u.Nome, new Preferencias(u.IaAtivada, u.NotificacoesAtivadas));
}

/// <summary>Funções que cada usuário liga ou desliga nas configurações do app (a API também respeita).</summary>
public sealed record Preferencias(bool IaAtivada, bool NotificacoesAtivadas);

/// <summary>Só os campos enviados mudam.</summary>
public sealed record AtualizarPreferenciasRequisicao(bool? IaAtivada = null, bool? NotificacoesAtivadas = null);
public sealed record AtualizarEuRequisicao(string? Nome);
public sealed record ApagarContaRequisicao(string Senha);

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
        eu.MapPut("/preferencias", AtualizarPreferenciasAsync).WithName("AtualizarPreferencias")
            .WithSummary("Liga ou desliga a IA e as notificações no celular (só os campos enviados mudam)");
        eu.MapPost("/apagar", ApagarAsync).WithName("ApagarEu")
            .WithSummary("Apaga a conta e todos os dados dela (bancos, transações, plano, IA). Pede a senha.");
        return app;
    }

    private static async Task<Results<NoContent, ValidationProblem, UnauthorizedHttpResult>> ApagarAsync(
        ApagarContaRequisicao req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, PragFyDbContext db,
        IOpenFinanceProvider openFinance, ILogger<ApagarContaRequisicao> log, CancellationToken ct)
    {
        var u = await usuarios.GetUserAsync(principal);
        if (u is null)
            return TypedResults.Unauthorized();
        if (string.IsNullOrEmpty(req.Senha) || !await usuarios.CheckPasswordAsync(u, req.Senha))
            return Problemas.Campo("senha", "Senha incorreta.");

        // Na Comercial, apagar os links na Belvo revoga os consentimentos. Se a Belvo falhar, a conta sai do PragFy mesmo assim
        foreach (var itemId in await db.Conexoes.Select(c => c.ItemId).ToListAsync(ct))
        {
            try { await openFinance.RemoverItemAsync(itemId, ct); }
            catch (Exception e) when (e is OpenFinanceIndisponivelException or HttpRequestException)
            {
                log.LogWarning(e, "Não foi possível apagar o item {ItemId} no agregador", itemId);
            }
        }

        // Todas as tabelas do usuário apagam em cascata; os tokens antigos caem na ValidacaoDoToken
        var r = await usuarios.DeleteAsync(u);
        if (!r.Succeeded)
            throw new InvalidOperationException("Não foi possível apagar a conta: " + string.Join("; ", r.Errors.Select(e => e.Description)));
        log.LogInformation("Conta {UsuarioId} apagada a pedido do usuário", u.Id);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<EuResposta>, UnauthorizedHttpResult>> ObterAsync(ClaimsPrincipal principal, UserManager<Usuario> usuarios)
    {
        var u = await usuarios.GetUserAsync(principal);
        return u is null ? TypedResults.Unauthorized() : TypedResults.Ok(EuResposta.De(u));
    }

    private static async Task<Results<Ok<EuResposta>, ValidationProblem, UnauthorizedHttpResult>> AtualizarAsync(
        AtualizarEuRequisicao req, ClaimsPrincipal principal, UserManager<Usuario> usuarios)
    {
        var nome = req.Nome?.Trim();
        if (nome is { Length: > 120 })
            return Problemas.Campo("nome", "Use no máximo 120 caracteres.");

        var u = await usuarios.GetUserAsync(principal);
        if (u is null)
            return TypedResults.Unauthorized();

        u.Nome = string.IsNullOrEmpty(nome) ? null : nome;
        await usuarios.UpdateAsync(u);
        return TypedResults.Ok(EuResposta.De(u));
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult>> AtualizarPreferenciasAsync(
        AtualizarPreferenciasRequisicao req, ClaimsPrincipal principal, UserManager<Usuario> usuarios)
    {
        var u = await usuarios.GetUserAsync(principal);
        if (u is null)
            return TypedResults.Unauthorized();

        if (req.IaAtivada is { } ia) u.IaAtivada = ia;
        if (req.NotificacoesAtivadas is { } notificacoes) u.NotificacoesAtivadas = notificacoes;
        var r = await usuarios.UpdateAsync(u);
        if (!r.Succeeded)
            throw new InvalidOperationException("Não foi possível salvar as preferências: " + string.Join("; ", r.Errors.Select(e => e.Description)));
        return TypedResults.NoContent();
    }
}
