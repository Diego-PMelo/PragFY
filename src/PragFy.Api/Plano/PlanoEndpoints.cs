using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Fases;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Plano;

namespace PragFy.Api.Plano;

public sealed record SituacaoResposta(
    decimal RendaMensal, decimal CustoDeVidaMensal, decimal PagamentoDividasMensal, decimal ResultadoMensal,
    decimal ReservaAtual, decimal MetaReserva, int MesesReservaMeta, OrigemDosNumeros Origem, int MesesComDados,
    decimal EconomiasEscolhidas, ComposicaoResposta? Composicao);

/// <summary>Como o PragFy chegou na renda e no custo de vida: o que é fixo, o variável típico e o que ficou de fora.</summary>
/// <param name="PorPadroes">Falso com poucos meses de histórico: aí é a média simples.</param>
public sealed record ComposicaoResposta(
    bool PorPadroes, int Meses, decimal RendaFixa, decimal RendaVariavel, decimal GastoFixo, decimal GastoVariavel, decimal Parcelas,
    IReadOnlyList<ItemFixo> Fixos, IReadOnlyList<ItemForaDoPadrao> ForaDoPadrao, IReadOnlyList<TotalPorDestino> Destinos);

/// <summary>13º, férias e FGTS dos meses analisados: fora do mês típico, com uma sugestão de destino pela fase.</summary>
public sealed record RendaExtraResposta(int Meses, decimal Total, IReadOnlyList<ItemRendaExtra> Itens, string Sugestao);

public sealed record PreferenciasResposta(EstrategiaQuitacao Estrategia, bool UsarExtra, decimal? ValorExtra, decimal? PagamentoMensal);

public sealed record DividaNoPlano(
    Guid Id, string Nome, string Banco, TipoDivida Tipo, decimal Saldo, decimal TaxaMensal, bool TaxaEstimada, bool Cara,
    int Ordem, int? QuitadaNoMes, bool PodeRenegociar);

public sealed record ProjecaoSoOMinimo(string Nome, decimal Hoje, decimal EmSeisMeses);

public sealed record PlanoDividasResposta(
    decimal TotalDividas,
    decimal PagamentoMensal,
    decimal PagamentoSugerido,
    decimal Extra,
    int? Meses,
    decimal JurosTotais,
    IReadOnlyList<decimal> SaldoPorMes,
    IReadOnlyList<DividaNoPlano> Dividas,
    int? MesesComOutraEstrategia,
    int? MesesSemOExtra,
    IReadOnlyList<ProjecaoSoOMinimo> SoOMinimo);

public sealed record PlanoResposta(
    Fase Fase,
    string MotivoFase,
    SituacaoResposta Situacao,
    PreferenciasResposta Preferencias,
    PlanoDividasResposta? Dividas,
    PlanoReserva? Reserva,
    PlanoCarteira? Carteira,
    RendaExtraResposta? RendaExtra);

public sealed record PreferenciasRequisicao(EstrategiaQuitacao Estrategia, bool UsarExtra, decimal? ValorExtra, decimal? PagamentoMensal);

public sealed record ReferenciaJurosResposta(DateOnly Inicio, DateOnly Fim, IReadOnlyDictionary<ModalidadeCredito, decimal> Medianas);

public static class PlanoEndpoints
{
    public static IEndpointRouteBuilder MapPlano(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("Plano").RequireAuthorization();
        g.MapGet("/plano", ObterAsync).WithName("ObterPlano").WithSummary("Fase do usuário e o plano dela (dívidas, reserva ou carteira)");
        g.MapPut("/plano/preferencias", SalvarPreferenciasAsync).WithName("SalvarPreferenciasPlano")
            .WithSummary("Estratégia de quitação, uso de um extra (13º) e quanto pagar por mês");
        g.MapGet("/dividas/{id:guid}/renegociar", RenegociarAsync).WithName("SimularRenegociacao")
            .WithSummary("Compara a taxa da dívida com o mercado e o próprio banco e sugere alternativas");
        app.MapGet("/api/juros/referencia", ReferenciaAsync).WithTags("Plano").WithName("ObterReferenciaJuros")
            .WithSummary("Medianas de juros de pessoa física publicadas pelo Banco Central").AllowAnonymous();
        return app;
    }

    private static async Task<Results<Ok<PlanoResposta>, ProblemHttpResult>> ObterAsync(ServicoPlano servico, CancellationToken ct)
    {
        var ctx = await servico.MontarAsync(ct);
        if (ctx is null)
            return TypedResults.Problem("Responda o diagnóstico para o PragFy montar o seu plano.", statusCode: StatusCodes.Status404NotFound, title: "Sem diagnóstico");

        var s = ctx.Situacao;
        var fase = DeterminacaoFase.Determinar(s);
        var p = ctx.Preferencias;

        PlanoDividasResposta? dividas = null;
        PlanoReserva? reserva = null;
        PlanoCarteira? carteira = null;

        switch (fase.Fase)
        {
            case Fase.SairDoVermelho:
                dividas = PlanoDeDividas(ctx);
                break;
            case Fase.CriarUmColchao:
                reserva = CalculoReserva.Calcular(s, s.GuardarPorMes);
                break;
            default:
                carteira = CalculoCarteira.Calcular(s, ctx.Diagnostico.ReacaoQueda, ctx.Diagnostico.Objetivos, ctx.TextoLivre);
                reserva = CalculoReserva.Calcular(s, carteira.AporteReserva);
                break;
        }

        var perfil = ctx.Perfil;
        var composicao = perfil is null ? null : new ComposicaoResposta(perfil.PorPadroes, perfil.MesesAnalisados, perfil.RendaFixa,
            perfil.RendaVariavelTipica, perfil.GastoFixo, perfil.GastoVariavelTipico, perfil.ParcelasTipicas, perfil.Fixos, perfil.ForaDoPadrao, perfil.Destinos);
        var rendaExtra = perfil is { RendaExtra.Count: > 0 }
            ? new RendaExtraResposta(perfil.MesesAnalisados, perfil.RendaExtra.Sum(r => r.Valor), perfil.RendaExtra, SugestaoRendaExtra(fase.Fase, s))
            : null;

        return TypedResults.Ok(new PlanoResposta(
            fase.Fase, fase.Motivo,
            new SituacaoResposta(s.RendaMensal, s.CustoDeVidaMensal, s.PagamentoDividasMensal, s.ResultadoMensal,
                s.ReservaAtual, s.MetaReserva, s.MesesReservaMeta, s.Origem, ctx.MesesComDados, s.EconomiasEscolhidas, composicao),
            new PreferenciasResposta(p.Estrategia, p.UsarExtra, p.ValorExtra, p.PagamentoMensal),
            dividas, reserva, carteira, rendaExtra));
    }

    /// <summary>Para onde vai a renda extra, pela fase: dívida cara, reserva ou carteira.</summary>
    internal static string SugestaoRendaExtra(Fase fase, SituacaoFinanceira s) => fase switch
    {
        Fase.SairDoVermelho when s.Dividas.Where(d => d.Saldo > 0).OrderByDescending(d => d.TaxaMensal).FirstOrDefault() is { } d =>
            $"Use para adiantar {d.Nome}: é a dívida de juros mais altos ({d.TaxaMensal * 100:0.#}% ao mês). Cada real pago nela deixa de render juros contra você.",
        Fase.SairDoVermelho =>
            "Use para cobrir o que falta no mês sem entrar no cheque especial e comece um colchão com o que sobrar.",
        Fase.CriarUmColchao =>
            "Guarde na reserva: dinheiro que não é de todo mês é o jeito mais rápido de completar o colchão.",
        _ =>
            "Divida entre a reserva e a carteira, na mesma proporção do plano: não conte com ele para as contas do mês.",
    };

    private static PlanoDividasResposta PlanoDeDividas(ContextoPlano ctx)
    {
        var s = ctx.Situacao;
        var p = ctx.Preferencias;
        var sugerido = s.CapacidadeParaDividas;
        var pagamento = p.PagamentoMensal ?? sugerido;
        var extra = p.UsarExtra ? p.ValorExtra ?? 0 : 0;

        var sim = SimulacaoDividas.Simular(s.Dividas, pagamento, p.Estrategia, extra);
        var outra = SimulacaoDividas.Simular(s.Dividas, pagamento,
            p.Estrategia == EstrategiaQuitacao.MaiorJuros ? EstrategiaQuitacao.MenorDivida : EstrategiaQuitacao.MaiorJuros, extra);
        int? semExtra = extra > 0 ? SimulacaoDividas.Simular(s.Dividas, pagamento, p.Estrategia).Meses : null;

        var porId = s.Dividas.ToDictionary(d => d.Id);
        var linhas = sim.Ordem.Select(q =>
        {
            var d = porId[q.Id];
            return new DividaNoPlano(d.Id, d.Nome, ctx.BancoDaDivida.GetValueOrDefault(d.Id, ""), d.Tipo, d.Saldo, d.TaxaMensal,
                d.TaxaEstimada, d.Cara, q.Ordem, q.QuitadaNoMes, Renegociacao.Modalidade(d.Tipo) is not null);
        }).ToList();

        var soMinimo = s.Dividas.Where(d => d.Tipo == TipoDivida.CartaoRotativo)
            .Select(d => new ProjecaoSoOMinimo(d.Nome, d.Saldo, SimulacaoDividas.SoOMinimo(d))).ToList();

        return new PlanoDividasResposta(s.Dividas.Sum(d => d.Saldo), pagamento, sugerido, extra, sim.Meses, sim.JurosTotais,
            sim.SaldoPorMes, linhas, outra.Meses, semExtra, soMinimo);
    }

    private static async Task<Results<Ok<PreferenciasResposta>, ValidationProblem>> SalvarPreferenciasAsync(
        PreferenciasRequisicao req, PragFyDbContext db, IUsuarioAtual usuario, CancellationToken ct)
    {
        if (req.ValorExtra is < 0 or > 10_000_000 || req.PagamentoMensal is < 0 or > 10_000_000)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["valores"] = ["Informe valores entre R$ 0 e R$ 10 milhões."] });
        if (!Enum.IsDefined(req.Estrategia))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["estrategia"] = ["Estratégia inválida."] });

        var p = await db.PreferenciasPlano.SingleOrDefaultAsync(ct);
        if (p is null)
        {
            p = PreferenciasPlano.Padrao(usuario.Id!);
            db.PreferenciasPlano.Add(p);
        }
        p.Atualizar(req.Estrategia, req.UsarExtra, req.ValorExtra, req.PagamentoMensal);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new PreferenciasResposta(p.Estrategia, p.UsarExtra, p.ValorExtra, p.PagamentoMensal));
    }

    private static async Task<Results<Ok<SimulacaoRenegociacao>, NotFound, ProblemHttpResult>> RenegociarAsync(
        Guid id, ServicoPlano servico, CancellationToken ct)
    {
        var ctx = await servico.MontarAsync(ct);
        if (ctx is null)
            return TypedResults.Problem("Responda o diagnóstico primeiro.", statusCode: StatusCodes.Status404NotFound, title: "Sem diagnóstico");

        var divida = ctx.Situacao.Dividas.FirstOrDefault(d => d.Id == id);
        if (divida is null)
            return TypedResults.NotFound();

        return TypedResults.Ok(Renegociacao.Simular(divida, ctx.Juros, ctx.BancoDaDivida.GetValueOrDefault(id), ctx.Diagnostico.Vinculo));
    }

    private static async Task<Results<Ok<ReferenciaJurosResposta>, ProblemHttpResult>> ReferenciaAsync(IJurosDeMercado juros, CancellationToken ct)
    {
        var r = await juros.ObterAsync(ct);
        return r is null
            ? TypedResults.Problem("O Banco Central não respondeu. Tente mais tarde.", statusCode: StatusCodes.Status503ServiceUnavailable)
            : TypedResults.Ok(new ReferenciaJurosResposta(r.Inicio, r.Fim, r.Modalidades.ToDictionary(m => m.Key, m => m.Value.Mediana)));
    }
}
