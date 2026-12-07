using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using PragFy.Api.Edicoes;
using PragFy.Api.Identidade;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Identidade;
using PragFy.Infrastructure.OpenFinance;
using PragFy.Infrastructure.OpenFinance.Belvo;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.OpenFinance;

/// <param name="Cpf">CPF do titular das contas (vai só para a Belvo; o PragFy não guarda).</param>
/// <param name="Nome">Nome do titular. Vazio: o nome da conta do PragFy.</param>
/// <param name="Retorno">Endereço do app para onde o widget volta (pragfy-comercial://..., ou exp://... no Expo Go).</param>
public sealed record WidgetRequisicao(string Cpf, string? Nome, string Retorno);

public sealed record WidgetResposta(string Url);

/// <param name="Novas">Conexões criadas agora (o banco aprovado no widget). Os dados chegam em seguida.</param>
public sealed record ConcluirConexaoResposta(List<ConexaoResposta> Novas);

/// <summary>
/// Conexão pelo widget da Belvo, na edição Comercial (docs/decisoes.md #10a): o app pede a URL do widget, o usuário
/// aprova no banco e volta; depois a Belvo avisa por webhook quando há dados novos.
/// </summary>
public static class BelvoEndpoints
{
    /// <summary>Esquemas para onde o retorno do widget pode redirecionar: só o próprio app (nunca um site).</summary>
    public static readonly string[] EsquemasDoApp = ["pragfy-comercial", "pragfy", "exp", "exps"];

    public static IEndpointRouteBuilder MapBelvo(this IEndpointRouteBuilder app)
    {
        var conexoes = app.MapGroup("/api/conexoes").WithTags("Open Finance").RequireAuthorization();
        conexoes.MapPost("/widget", WidgetAsync).WithName("AbrirWidget")
            .WithSummary("URL do widget da Belvo para conectar um banco (edição Comercial). Pede o CPF do titular, que não fica guardado.");
        conexoes.MapPost("/belvo/concluir", ConcluirAsync).WithName("ConcluirConexaoBelvo")
            .WithSummary("Depois do widget: cadastra os bancos aprovados e pede a primeira sincronização");

        app.MapGet("/api/conexoes/belvo/retorno", Retorno).WithName("RetornoWidgetBelvo").WithTags("Open Finance")
            .WithSummary("Para onde o widget volta: redireciona para o app").AllowAnonymous().ExcludeFromDescription();

        app.MapPost("/api/webhooks/belvo", WebhookAsync).WithName("WebhookBelvo").WithTags("Open Finance")
            .WithSummary("Avisos da Belvo (dados novos, consentimento vencido)").AllowAnonymous().ExcludeFromDescription();
        return app;
    }

    private static async Task<Results<Ok<WidgetResposta>, ValidationProblem, ProblemHttpResult, Conflict<ProblemDetails>>> WidgetAsync(
        WidgetRequisicao req, HttpContext http, ClienteBelvo belvo, IOptions<OpcoesBelvo> opcoes, IFeatureManager features,
        Microsoft.AspNetCore.Identity.UserManager<Usuario> usuarios, IUsuarioAtual usuario, ILogger<WidgetRequisicao> log, CancellationToken ct)
    {
        if (!await features.IsEnabledAsync(Funcionalidades.ConexaoPorWidget))
            return SemWidget();

        if (Cpf.Normalizar(req.Cpf) is not { } cpf)
            return Problemas.Campo("cpf", "CPF inválido. Confira os 11 números.");
        if (!RetornoDoApp(req.Retorno))
            return Problemas.Campo("retorno", "Endereço de retorno inválido.");

        var conta = await usuarios.FindByIdAsync(usuario.Id!);
        var nome = (string.IsNullOrWhiteSpace(req.Nome) ? conta?.Nome : req.Nome)?.Trim();
        if (string.IsNullOrEmpty(nome))
            return Problemas.Campo("nome", "Informe o nome do titular, como está no banco.");

        var retorno = $"{UrlPublica(http, opcoes.Value)}/api/conexoes/belvo/retorno?retorno={Uri.EscapeDataString(req.Retorno)}";
        try
        {
            var token = await belvo.CriarTokenDoWidgetAsync(
                new PedidoWidget(usuario.Id!, cpf, nome, $"{retorno}&resultado=sucesso", $"{retorno}&resultado=saida", $"{retorno}&resultado=evento"), ct);
            return TypedResults.Ok(new WidgetResposta(belvo.UrlDoWidget(token, usuario.Id!)));
        }
        catch (Exception e) when (e is OpenFinanceIndisponivelException or HttpRequestException)
        {
            // A resposta da Belvo pode citar o CPF: fica só no log do servidor
            log.LogWarning(e, "Não foi possível abrir o widget da Belvo");
            return Problemas.OpenFinanceIndisponivel("Não foi possível abrir a conexão com os bancos agora. Tente de novo em alguns minutos.");
        }
    }

    /// <summary>
    /// Cadastra os links do usuário que a Belvo tem e o PragFy ainda não. Não confia em id vindo do app: busca na Belvo
    /// pelo <c>external_id</c>, que é o id do usuário logado.
    /// </summary>
    private static async Task<Results<Ok<ConcluirConexaoResposta>, ProblemHttpResult, Conflict<ProblemDetails>>> ConcluirAsync(
        PragFyDbContext db, BelvoProvider belvo, IFilaDeSincronizacao fila, IFeatureManager features, IUsuarioAtual usuario,
        TimeProvider relogio, ILogger<ConcluirConexaoResposta> log, CancellationToken ct)
    {
        if (!await features.IsEnabledAsync(Funcionalidades.ConexaoPorWidget))
            return SemWidget();

        List<BelvoLink> links;
        try
        {
            links = await belvo.LinksDoUsuarioAsync(usuario.Id!, ct);
        }
        catch (Exception e) when (e is OpenFinanceIndisponivelException or HttpRequestException)
        {
            log.LogWarning(e, "Não foi possível listar os links da Belvo");
            return Problemas.OpenFinanceIndisponivel("Não foi possível falar com a Belvo agora. Tente de novo em alguns minutos.");
        }

        var agora = relogio.GetUtcNow();
        var novas = new List<ConexaoResposta>();
        foreach (var link in links.Where(l => l.ExternalId == usuario.Id && l.Status is not ("invalid" or "token_required")))
        {
            if (await RegistrarAsync(db, belvo, usuario.Id!, link.Id, agora, ct) is not { } conexao) continue;
            await fila.EnfileirarAsync(usuario.Id!, conexao.Id, ct);
            await db.Entry(conexao).ReloadAsync(ct);
            novas.Add(new ConexaoResposta(conexao.Id, conexao.ItemId, conexao.Banco, conexao.CorBanco, conexao.Status,
                conexao.SincronizadoEm, conexao.AutorizacaoExpiraEm, conexao.AutorizacaoVencendo(agora), conexao.ErroSincronizacao,
                await db.Contas.CountAsync(c => c.ConexaoId == conexao.Id, ct)));
        }
        return TypedResults.Ok(new ConcluirConexaoResposta(novas));
    }

    /// <summary>O widget volta aqui (https) e o redirecionamento leva ao app. Só vai para os esquemas do app.</summary>
    private static IResult Retorno(string? retorno, string? resultado)
    {
        if (!RetornoDoApp(retorno))
            return Results.Content("<p>Pronto. Pode voltar para o PragFy.</p>", "text/html; charset=utf-8");
        var separador = retorno!.Contains('?') ? '&' : '?';
        var valor = resultado is "sucesso" or "saida" or "evento" ? resultado : "sucesso";
        return Results.Redirect($"{retorno}{separador}resultado={valor}");
    }

    /// <summary>
    /// Webhook da Belvo. Aceita só com o token combinado (header Authorization, com ou sem "Bearer", ou ?token=).
    /// Depois de autenticado, sempre responde 200: um aviso que o PragFy não usa não deve ser reenviado.
    /// </summary>
    private static async Task<IResult> WebhookAsync(
        BelvoWebhook aviso, HttpContext http, PragFyDbContext db, UsuarioAtual usuarioAtual, BelvoProvider belvo,
        IFilaDeSincronizacao fila, IOptions<OpcoesBelvo> opcoes, IOptions<OpcoesPragFy> edicao, TimeProvider relogio,
        ILogger<BelvoWebhook> log, CancellationToken ct)
    {
        if (!TokenValido(http.Request, opcoes.Value.TokenWebhook))
            return Results.Unauthorized();
        if (edicao.Value.Edicao != Domain.Edicoes.Edicao.Comercial || string.IsNullOrEmpty(aviso.LinkId))
            return Results.Ok();

        var codigo = aviso.WebhookCode ?? "";
        var conexao = await db.Conexoes.IgnoreQueryFilters().SingleOrDefaultAsync(c => c.ItemId == aviso.LinkId, ct);
        var agora = relogio.GetUtcNow();

        if (conexao is null)
        {
            // O usuário aprovou no banco mas não voltou ao app: o link chega pelo webhook e é cadastrado aqui,
            // se a Belvo confirmar que é de um usuário do PragFy
            if (codigo == "link_deleted" || !Guid.TryParse(aviso.ExternalId, out _)) return Results.Ok();
            try
            {
                var link = await belvo.LinkAsync(aviso.LinkId, ct);
                if (link?.ExternalId is not { } dono || !await db.Users.AnyAsync(u => u.Id == dono, ct)) return Results.Ok();
                usuarioAtual.DefinirParaTarefa(dono);
                conexao = await RegistrarAsync(db, belvo, dono, link.Id, agora, ct);
            }
            catch (Exception e) when (e is OpenFinanceIndisponivelException or HttpRequestException)
            {
                log.LogWarning(e, "Webhook da Belvo para um link desconhecido não pôde ser conferido");
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable);   // a Belvo tenta de novo
            }
            if (conexao is null) return Results.Ok();
        }

        usuarioAtual.DefinirParaTarefa(conexao.UsuarioId);
        conexao = await db.Conexoes.SingleAsync(c => c.Id == conexao.Id, ct);

        switch (codigo)
        {
            case "openfinance_consent_expired" or "openfinance_consent_with_unrecoverable_resources" or "link_deleted":
                conexao.MarcarErro(codigo == "openfinance_consent_expired"
                    ? "O consentimento venceu. Remova a conexão e conecte o banco de novo."
                    : "O banco encerrou o acesso aos dados. Remova a conexão e conecte o banco de novo.");
                db.Notificacoes.Add(Notificacao.Criar(conexao.UsuarioId, Notificacao.TipoErroConexao,
                    $"{conexao.Banco}: conexão encerrada", "Conecte o banco de novo no app para continuar recebendo os dados.", "/conexoes", agora));
                await db.SaveChangesAsync(ct);
                break;
            case "":
                break;
            default:
                // historical_update, new_transactions_available, new_bills_available, consentimento renovado...
                await fila.EnfileirarAsync(conexao.UsuarioId, conexao.Id, ct);
                break;
        }
        return Results.Ok();
    }

    /// <summary>Cria a conexão de um link da Belvo. Nulo se o link já estiver cadastrado ou não existir mais.</summary>
    private static async Task<Conexao?> RegistrarAsync(
        PragFyDbContext db, BelvoProvider belvo, string usuarioId, string linkId, DateTimeOffset agora, CancellationToken ct)
    {
        if (await db.Conexoes.IgnoreQueryFilters().AnyAsync(c => c.ItemId == linkId, ct)) return null;
        if (await belvo.ObterItemAsync(linkId, ct) is not { } item) return null;

        var conexao = Conexao.Criar(usuarioId, item, Conexao.OrigemBelvo, agora);
        db.Conexoes.Add(conexao);
        try
        {
            await db.SaveChangesAsync(ct);
            return conexao;
        }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            // O webhook e o app cadastraram o mesmo link ao mesmo tempo: o índice único segura o segundo
            db.Entry(conexao).State = EntityState.Detached;
            return null;
        }
    }

    internal static bool RetornoDoApp(string? retorno) =>
        Uri.TryCreate(retorno, UriKind.Absolute, out var uri) && EsquemasDoApp.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase);

    internal static bool TokenValido(HttpRequest req, string? esperado)
    {
        if (string.IsNullOrEmpty(esperado)) return false;   // sem token configurado, nenhum webhook entra
        var informado = req.Headers.Authorization.FirstOrDefault() is { Length: > 0 } cabecalho
            ? (cabecalho.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? cabecalho[7..] : cabecalho).Trim()
            : req.Query["token"].FirstOrDefault();
        return informado is not null
               && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(esperado), Encoding.UTF8.GetBytes(informado));
    }

    private static string UrlPublica(HttpContext http, OpcoesBelvo opcoes) =>
        string.IsNullOrWhiteSpace(opcoes.UrlPublica)
            ? $"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}"
            : opcoes.UrlPublica.TrimEnd('/');

    private static Conflict<ProblemDetails> SemWidget() =>
        TypedResults.Conflict(new ProblemDetails
        {
            Title = "Conexão pelo Meu Pluggy",
            Detail = "Nesta edição os bancos são conectados pelo Meu Pluggy, com o itemId.",
        });
}
