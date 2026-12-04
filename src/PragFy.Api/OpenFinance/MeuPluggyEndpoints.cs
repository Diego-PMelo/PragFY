using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using PragFy.Api.Edicoes;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.OpenFinance.Pluggy;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Protecao;

namespace PragFy.Api.OpenFinance;

/// <param name="Configuradas">A conta tem credenciais para ler os bancos dela.</param>
/// <param name="Origem">"conta" (cadastradas no app) ou "servidor" (as do .env, só para o dono).</param>
/// <param name="ClientIdFinal">Os últimos caracteres do Client ID, para conferir qual está em uso. O secret nunca volta.</param>
public sealed record CredenciaisMeuPluggyResposta(bool Configuradas, string? Origem, string? ClientIdFinal, DateTimeOffset? AtualizadaEm);

public sealed record SalvarCredenciaisMeuPluggyRequisicao(string? ClientId, string? ClientSecret);

/// <summary>As credenciais do Meu Pluggy de cada conta (ADR 0015): cada conta lê os bancos do próprio Meu Pluggy.</summary>
public static class MeuPluggyEndpoints
{
    private const int TamanhoMaximo = 100;

    public static IEndpointRouteBuilder MapMeuPluggy(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/eu/meu-pluggy").WithTags("Open Finance").RequireAuthorization();
        g.MapGet("/", ObterAsync).WithName("ObterCredenciaisMeuPluggy")
            .WithSummary("Se a conta tem credenciais do Meu Pluggy e de onde vêm (o secret nunca volta)");
        g.MapPut("/", SalvarAsync).WithName("SalvarCredenciaisMeuPluggy")
            .WithSummary("Confere o Client ID e o Client Secret na Pluggy e guarda, com o secret criptografado");
        return app;
    }

    private static async Task<Results<Ok<CredenciaisMeuPluggyResposta>, ProblemHttpResult>> ObterAsync(IFonteDeCredenciaisPluggy fonte, CancellationToken ct)
    {
        try
        {
            return TypedResults.Ok(Resposta(await fonte.ResolverAsync(ct)));
        }
        catch (SegredoIndisponivelException e)
        {
            return TypedResults.Problem(e.Message, statusCode: StatusCodes.Status503ServiceUnavailable, title: "Credenciais indisponíveis");
        }
    }

    private static async Task<Results<Ok<CredenciaisMeuPluggyResposta>, ValidationProblem, ProblemHttpResult, Conflict<ProblemDetails>>> SalvarAsync(
        SalvarCredenciaisMeuPluggyRequisicao req, PragFyDbContext db, IOpenFinanceProvider openFinance, CofreDeSegredos cofre,
        IUsuarioAtual usuario, IFeatureManager features, TimeProvider relogio, CancellationToken ct)
    {
        if (await features.IsEnabledAsync(Funcionalidades.ConexaoPorWidget))
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Conexão pelo widget",
                Detail = "Nesta edição os bancos são conectados pelo widget dentro do app, sem credenciais próprias.",
            });

        var clientId = req.ClientId?.Trim() ?? "";
        var clientSecret = req.ClientSecret?.Trim() ?? "";
        var erros = new Dictionary<string, string[]>();
        if (clientId.Length is 0 or > TamanhoMaximo) erros["clientId"] = ["Cole o Client ID da sua aplicação no dashboard.pluggy.ai."];
        if (clientSecret.Length is 0 or > TamanhoMaximo) erros["clientSecret"] = ["Cole o Client Secret da sua aplicação no dashboard.pluggy.ai."];
        if (erros.Count > 0) return TypedResults.ValidationProblem(erros);

        if (!cofre.Configurado)
            return TypedResults.Problem(
                "O servidor não tem a chave para guardar segredos. Defina CHAVE_SEGREDOS no .env (o iniciar.cmd cria uma) e reinicie a API.",
                statusCode: StatusCodes.Status503ServiceUnavailable, title: "Servidor sem chave de segredos");

        try
        {
            if (!await openFinance.CredenciaisValidasAsync(clientId, clientSecret, ct))
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["clientSecret"] = ["A Pluggy recusou estas credenciais. Confira o Client ID e o Client Secret (o secret vale 180 dias)."],
                });
        }
        catch (Exception e) when (e is OpenFinanceIndisponivelException or HttpRequestException)
        {
            return TypedResults.Problem("Não foi possível falar com a Pluggy agora. Tente de novo em instantes.",
                statusCode: StatusCodes.Status503ServiceUnavailable, title: "Open Finance indisponível");
        }

        var usuarioId = usuario.Id!;
        var agora = relogio.GetUtcNow();
        var protegido = cofre.Proteger(clientSecret, usuarioId);
        var existente = await db.CredenciaisPluggy.SingleOrDefaultAsync(ct);
        if (existente is null)
            db.CredenciaisPluggy.Add(CredencialPluggy.Criar(usuarioId, clientId, protegido, agora));
        else
            existente.Trocar(clientId, protegido, agora);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(new CredenciaisMeuPluggyResposta(true, "conta", Final(clientId), agora));
    }

    private static CredenciaisMeuPluggyResposta Resposta(CredenciaisResolvidas? c) =>
        c is null
            ? new(false, null, null, null)
            : new(true, c.Origem == OrigemCredenciais.Conta ? "conta" : "servidor", Final(c.Credenciais.ClientId), c.AtualizadaEm);

    private static string Final(string clientId) => clientId.Length <= 4 ? clientId : clientId[^4..];
}
