using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;
using PragFy.Domain.Diagnosticos;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Protecao;

namespace PragFy.Infrastructure.Plano;

/// <summary>Tudo o que o plano precisa, já lido do banco e do Bacen.</summary>
public sealed record ContextoPlano(
    SituacaoFinanceira Situacao,
    Diagnostico Diagnostico,
    string? TextoLivre,
    PreferenciasPlano Preferencias,
    ReferenciaJuros? Juros,
    IReadOnlyDictionary<Guid, string> BancoDaDivida,
    int MesesComDados);

/// <summary>
/// Monta a situação financeira do usuário logado. Com Open Finance, usa a média dos últimos
/// 3 meses completos; sem ele (ou sem histórico), usa o que o usuário informou no diagnóstico.
/// </summary>
public sealed class ServicoPlano(PragFyDbContext db, IJurosDeMercado juros, ProtecaoDeTexto protecao, TimeProvider relogio)
{
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly string[] CategoriasDeDivida = ["parcelas", "juros"];
    private static readonly string[] VinculosDeRendaVariavel = ["autonomo", "informal", "empresario"];
    public const int MesesDeHistorico = 3;

    /// <summary>Nulo enquanto o usuário não respondeu o diagnóstico.</summary>
    public async Task<ContextoPlano?> MontarAsync(CancellationToken ct)
    {
        var diagnostico = await db.Diagnosticos.AsNoTracking().SingleOrDefaultAsync(ct);
        if (diagnostico is null) return null;

        var preferencias = await db.PreferenciasPlano.AsNoTracking().SingleOrDefaultAsync(ct)
                           ?? PreferenciasPlano.Padrao(diagnostico.UsuarioId);
        var referencia = await juros.ObterAsync(ct);

        var dividasDb = await (from d in db.Dividas
                               join c in db.Conexoes on d.ConexaoId equals c.Id
                               select new { Divida = d, c.Banco }).AsNoTracking().ToListAsync(ct);
        var dividas = dividasDb.Select(x => ParaPlano(x.Divida, referencia)).ToList();

        // Últimos meses completos, no fuso de Brasília
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Brasilia).DateTime);
        var fimJanela = new DateOnly(hoje.Year, hoje.Month, 1);
        var inicioJanela = fimJanela.AddMonths(-MesesDeHistorico);
        var transacoes = await db.Transacoes.AsNoTracking()
            .Where(t => t.Data >= inicioJanela && t.Data < fimJanela)
            .Select(t => new { t.Data, t.Valor, t.Direcao, t.CategoriaId })
            .ToListAsync(ct);
        var meses = transacoes.Select(t => (t.Data.Year, t.Data.Month)).Distinct().Count();

        decimal renda, custo, pagamentoDividas;
        OrigemDosNumeros origem;
        if (meses > 0)
        {
            bool Transferencia(string? id) => id is not null && CatalogoCategorias.Obter(id)?.Tipo == TipoMovimento.Transferencia;
            var contam = transacoes.Where(t => !Transferencia(t.CategoriaId)).ToList();
            renda = contam.Where(t => t.Direcao == Direcao.Entrada).Sum(t => t.Valor) / meses;
            pagamentoDividas = contam.Where(t => t.Direcao == Direcao.Saida && CategoriasDeDivida.Contains(t.CategoriaId)).Sum(t => t.Valor) / meses;
            custo = contam.Where(t => t.Direcao == Direcao.Saida && !CategoriasDeDivida.Contains(t.CategoriaId)).Sum(t => t.Valor) / meses;
            origem = OrigemDosNumeros.OpenFinance;
        }
        else
        {
            // O custo de vida informado inclui as parcelas (é o que a pergunta pede)
            pagamentoDividas = dividas.Sum(d => d.ParcelaMinima);
            renda = diagnostico.RendaMensal ?? 0;
            custo = Math.Max(0, (diagnostico.CustoDeVidaMensal ?? 0) - pagamentoDividas);
            origem = OrigemDosNumeros.Diagnostico;
        }

        // Reserva: saldo das poupanças conectadas; sem elas, o que o usuário informou
        var poupancas = await db.Contas.Where(c => c.Tipo == TipoConta.Poupanca).Select(c => c.Saldo).ToListAsync(ct);
        var reserva = poupancas.Count > 0 ? poupancas.Sum() : diagnostico.ReservaAtual ?? 0;

        var economias = await db.EconomiasSugeridas.Where(e => e.Escolhida).SumAsync(e => e.EconomiaMensal, ct);

        var situacao = new SituacaoFinanceira(
            decimal.Round(renda, 2), decimal.Round(custo, 2), decimal.Round(pagamentoDividas, 2), reserva,
            RendaVariavel: VinculosDeRendaVariavel.Contains(diagnostico.Vinculo),
            ContasAtrasadas: diagnostico.OutraDivida == "atrasadas",
            dividas, origem, economias);

        return new ContextoPlano(situacao, diagnostico, protecao.AbrirTextoLivre(diagnostico.TextoLivreProtegido), preferencias,
            referencia, dividasDb.ToDictionary(x => x.Divida.Id, x => x.Banco), meses);
    }

    /// <summary>Taxa do banco; sem ela, a mediana do Bacen para a modalidade; sem as duas, uma estimativa.</summary>
    internal static DividaPlano ParaPlano(Divida d, ReferenciaJuros? referencia)
    {
        var taxa = d.TaxaMensal;
        if (taxa is null && Renegociacao.Modalidade(d.Tipo) is { } m)
            taxa = referencia?.Mediana(m);
        return new DividaPlano(d.Id, d.Nome, d.Tipo, d.Saldo, taxa ?? RegrasDoPlano.TaxaPadrao(d.Tipo), d.TaxaMensal is null, d.ParcelaMensal ?? 0);
    }
}
