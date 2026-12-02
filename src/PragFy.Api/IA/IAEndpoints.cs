using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.IA;
using PragFy.Infrastructure.IA;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.IA;

public sealed record LeituraResposta(string Titulo, string Resumo, IReadOnlyList<string> PontosDeAtencao, IReadOnlyList<string> OQueEstaBom,
    string PrimeiroPasso, DateTimeOffset GeradaEm);

public sealed record EconomiaResposta(Guid Id, string CategoriaId, string Titulo, string Detalhe, decimal ValorAtual, decimal EconomiaMensal,
    Dificuldade Dificuldade, bool Escolhida);

public sealed record EconomiasResposta(IReadOnlyList<EconomiaResposta> Sugestoes, decimal TotalEscolhido, DateTimeOffset? GeradasEm);

public sealed record EscolherEconomiaRequisicao(bool Escolhida);

public sealed record PerguntaRequisicao(string Pergunta, string? Sobre);

public sealed record PerguntaResposta(string Resposta);

public sealed record SugestoesResposta(int Sugeridas);

public sealed record AnaliseResposta(Guid Id, string Mes, string Titulo, string Texto, IReadOnlyList<string> Mudancas, string ProximoMes, DateTimeOffset GeradaEm);

public sealed record GerarAnaliseRequisicao(string? Mes);

public sealed record UsoResposta(string Mes, int Chamadas, long TokensEntrada, long TokensSaida, long TokensCacheLidos, decimal CustoEstimadoEmDolares);

public static class IAEndpoints
{
    public static IEndpointRouteBuilder MapIA(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("IA").RequireAuthorization();

        g.MapGet("/ia/leitura", ObterLeituraAsync).WithName("ObterLeituraIA").WithSummary("Última leitura do diagnóstico feita pela IA");
        g.MapPost("/ia/leitura", GerarLeituraAsync).WithName("GerarLeituraIA").WithSummary("Faz (ou refaz) a leitura do diagnóstico")
            .Produces<LeituraResposta>().ComErrosDaIA().ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/ia/economias", ListarEconomiasAsync).WithName("ListarEconomias").WithSummary("Economias sugeridas e as escolhidas");
        g.MapPost("/ia/economias", GerarEconomiasAsync).WithName("GerarEconomias").WithSummary("A IA analisa os gastos e sugere onde economizar")
            .Produces<EconomiasResposta>().ComErrosDaIA().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        g.MapPut("/ia/economias/{id:guid}", EscolherAsync).WithName("EscolherEconomia").WithSummary("Marca se o usuário quer tentar a economia");

        g.MapPost("/transacoes/pendentes/sugerir", SugerirCategoriasAsync).WithName("SugerirCategorias")
            .WithSummary("A IA sugere a categoria das transações pendentes (o usuário confirma)")
            .Produces<SugestoesResposta>().ComErrosDaIA();

        g.MapPost("/ia/perguntar", PerguntarAsync).WithName("PerguntarIA").WithSummary("Pergunte à IA: dúvidas sobre dinheiro, sem indicação de produtos")
            .Produces<PerguntaResposta>().ComErrosDaIA().ProducesValidationProblem();

        g.MapGet("/analises", ListarAnalisesAsync).WithName("ListarAnalises").WithSummary("Análises mensais da IA");
        g.MapPost("/analises/gerar", GerarAnaliseAsync).WithName("GerarAnalise").WithSummary("Gera agora a análise de um mês (padrão: o último completo)")
            .Produces<AnaliseResposta>().ComErrosDaIA().ProducesProblem(StatusCodes.Status404NotFound).ProducesValidationProblem();

        g.MapGet("/ia/uso", UsoAsync).WithName("ObterUsoIA").WithSummary("Uso e custo estimado da IA no mês");
        return app;
    }

    private static async Task<Results<Ok<LeituraResposta>, NotFound>> ObterLeituraAsync(ServicoIA ia, CancellationToken ct) =>
        await ia.ObterLeituraAsync(ct) is { } l ? TypedResults.Ok(Mapear(l.Leitura, l.GeradaEm)) : TypedResults.NotFound();

    private static Task<IResult> GerarLeituraAsync(ServicoIA ia, CancellationToken ct) => ComIA(async () =>
        await ia.GerarLeituraAsync(ct) is { } l ? TypedResults.Ok(Mapear(l.Leitura, l.GeradaEm)) : SemDiagnostico());

    private static async Task<EconomiasResposta> ListarEconomiasAsync(PragFyDbContext db, CancellationToken ct)
    {
        var lista = await db.EconomiasSugeridas.AsNoTracking().OrderByDescending(e => e.EconomiaMensal).ToListAsync(ct);
        return new EconomiasResposta(lista.Select(Mapear).ToList(), lista.Where(e => e.Escolhida).Sum(e => e.EconomiaMensal),
            lista.Count == 0 ? null : lista.Max(e => e.GeradaEm));
    }

    private static Task<IResult> GerarEconomiasAsync(ServicoIA ia, PragFyDbContext db, CancellationToken ct) => ComIA(async () =>
    {
        var novas = await ia.GerarEconomiasAsync(ct);
        if (novas is null) return SemDiagnostico();
        if (novas.Count == 0)
            return TypedResults.Problem("Conecte um banco e espere fechar um mês: a IA precisa dos seus gastos para sugerir economias.",
                statusCode: StatusCodes.Status409Conflict, title: "Sem gastos para analisar");
        return TypedResults.Ok(await ListarEconomiasAsync(db, ct));
    });

    private static async Task<Results<Ok<EconomiaResposta>, NotFound>> EscolherAsync(Guid id, EscolherEconomiaRequisicao req, PragFyDbContext db, CancellationToken ct)
    {
        var e = await db.EconomiasSugeridas.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return TypedResults.NotFound();
        e.Escolher(req.Escolhida);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(Mapear(e));
    }

    private static Task<IResult> SugerirCategoriasAsync(ServicoIA ia, CancellationToken ct) =>
        ComIA(async () => TypedResults.Ok(new SugestoesResposta(await ia.SugerirCategoriasAsync(ct))));

    private static Task<IResult> PerguntarAsync(PerguntaRequisicao req, ServicoIA ia, CancellationToken ct) => ComIA(async () =>
    {
        if (string.IsNullOrWhiteSpace(req.Pergunta) || req.Pergunta.Length > ServicoIA.TamanhoMaximoPergunta)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["pergunta"] = [$"Escreva a pergunta com até {ServicoIA.TamanhoMaximoPergunta} caracteres."],
            });
        return TypedResults.Ok(new PerguntaResposta(await ia.ResponderAsync(req.Pergunta, req.Sobre, ct)));
    });

    private static async Task<List<AnaliseResposta>> ListarAnalisesAsync(PragFyDbContext db, CancellationToken ct) =>
        (await db.AnalisesMensais.AsNoTracking().OrderByDescending(a => a.Mes).Take(12).ToListAsync(ct)).Select(Mapear).ToList();

    private static Task<IResult> GerarAnaliseAsync(GerarAnaliseRequisicao req, ServicoIA ia, CancellationToken ct) => ComIA(async () =>
    {
        if (req.Mes is not null && !DateOnly.TryParseExact(req.Mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["mes"] = ["Use o formato AAAA-MM."] });
        return await ia.GerarAnaliseAsync(req.Mes, ct) is { } a ? TypedResults.Ok(Mapear(a)) : SemDiagnostico();
    });

    private static async Task<UsoResposta> UsoAsync(PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var inicio = new DateTimeOffset(agora.Year, agora.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var usos = await db.UsosIA.AsNoTracking().Where(u => u.CriadoEm >= inicio).ToListAsync(ct);
        var custo = usos.Sum(u => PrecoModelo.Opus55.CustoEmDolares(u.TokensEntrada, u.TokensSaida, u.TokensCacheLidos, u.TokensCacheCriados, u.EmLote));
        return new UsoResposta(inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture), usos.Count, usos.Sum(u => u.TokensEntrada),
            usos.Sum(u => u.TokensSaida), usos.Sum(u => u.TokensCacheLidos), custo);
    }

    /// <summary>Converte as falhas da IA em respostas que o app sabe mostrar.</summary>
    private static async Task<IResult> ComIA(Func<Task<IResult>> acao)
    {
        try
        {
            return await acao();
        }
        catch (IaIndisponivelException e)
        {
            return TypedResults.Problem(e.Message, statusCode: StatusCodes.Status503ServiceUnavailable, title: "IA indisponível");
        }
        catch (IaRecusouException e)
        {
            return TypedResults.Problem(e.Message, statusCode: StatusCodes.Status422UnprocessableEntity, title: "A IA não respondeu");
        }
        catch (IaDesligadaException e)
        {
            return TypedResults.Problem(e.Message, statusCode: StatusCodes.Status403Forbidden, title: "IA desligada");
        }
    }

    /// <summary>Documenta no OpenAPI as falhas que <see cref="ComIA"/> devolve (503, 422 e 403).</summary>
    private static RouteHandlerBuilder ComErrosDaIA(this RouteHandlerBuilder rota) =>
        rota.ProducesProblem(StatusCodes.Status503ServiceUnavailable).ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status403Forbidden);

    private static IResult SemDiagnostico() =>
        TypedResults.Problem("Responda o diagnóstico primeiro.", statusCode: StatusCodes.Status404NotFound, title: "Sem diagnóstico");

    private static LeituraResposta Mapear(LeituraDiagnostico l, DateTimeOffset em) =>
        new(l.Titulo, l.Resumo, l.PontosDeAtencao, l.OQueEstaBom, l.PrimeiroPasso, em);

    private static EconomiaResposta Mapear(EconomiaSugerida e) =>
        new(e.Id, e.CategoriaId, e.Titulo, e.Detalhe, e.ValorAtual, e.EconomiaMensal, e.Dificuldade, e.Escolhida);

    private static AnaliseResposta Mapear(AnaliseMensal a) => new(a.Id, a.Mes, a.Titulo, a.Texto, a.Mudancas, a.ProximoMes, a.GeradaEm);
}
