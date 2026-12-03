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
    int MesesComDados,
    PerfilDoMes? Perfil);

/// <summary>
/// Monta a situação financeira do usuário logado. Com Open Finance, usa o mês típico dos últimos
/// 6 meses completos (fixo, variável e o que ficou fora do padrão, ver <see cref="AnaliseDePadroes"/>);
/// sem ele (ou sem histórico), usa o que o usuário informou no diagnóstico.
/// </summary>
public sealed class ServicoPlano(PragFyDbContext db, IJurosDeMercado juros, ProtecaoDeTexto protecao, TimeProvider relogio)
{
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly string[] VinculosDeRendaVariavel = ["autonomo", "informal", "empresario"];

    /// <summary>Meses completos analisados para achar o que é fixo. A IA usa os 3 mais recentes para os gastos por categoria.</summary>
    public const int MesesDeHistorico = 6;

    /// <summary>Hoje no fuso de Brasília.</summary>
    public DateOnly Hoje() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Brasilia).DateTime);

    /// <summary>
    /// O mês típico do usuário logado, pelos últimos meses completos. Nulo sem nenhuma transação nesses meses.
    /// </summary>
    public async Task<PerfilDoMes?> PerfilDoMesAsync(CancellationToken ct)
    {
        var primeiro = await db.Transacoes.OrderBy(t => t.Data).Select(t => (DateOnly?)t.Data).FirstOrDefaultAsync(ct);
        if (primeiro is null) return null;

        var meses = AnaliseDePadroes.MesesCompletos(Hoje(), MesesDeHistorico, primeiro);
        if (meses.Count == 0) return null;
        var inicio = meses[0];
        var fim = meses[^1].AddMonths(1);
        var transacoes = await db.Transacoes.AsNoTracking().Where(t => t.Data >= inicio && t.Data < fim).ToListAsync(ct);
        if (transacoes.Count == 0) return null;

        var regras = await db.RegrasNatureza.AsNoTracking().ToDictionaryAsync(r => (r.Direcao, r.ChaveGrupo), r => r.Natureza, ct);
        return AnaliseDePadroes.Analisar(transacoes, meses, regras);
    }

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

        // O mês típico dos últimos meses completos: fixo + variável típico, sem o que fugiu do padrão
        var perfil = await PerfilDoMesAsync(ct);

        decimal renda, custo, pagamentoDividas;
        OrigemDosNumeros origem;
        if (perfil is not null)
        {
            renda = perfil.Renda;
            custo = perfil.CustoDeVida;
            pagamentoDividas = perfil.ParcelasTipicas;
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

        // Reserva: o que está guardado (poupança, caixinhas, CDB), o mesmo "Guardado" do app; Tesouro, fundos e ações são investimento.
        // Sem nada conectado, o que o usuário informou.
        var poupancas = await db.Contas.Where(c => c.Tipo == TipoConta.Poupanca).Select(c => c.Saldo).ToListAsync(ct);
        var aplicacoes = (await db.Investimentos.Select(i => new { i.Tipo, i.Subtipo, i.Saldo }).ToListAsync(ct))
            .Where(i => CalculoPatrimonio.EhGuardado(i.Tipo, i.Subtipo)).Select(i => i.Saldo).ToList();
        var reserva = poupancas.Count + aplicacoes.Count > 0 ? poupancas.Sum() + aplicacoes.Sum() : diagnostico.ReservaAtual ?? 0;

        var economias = await db.EconomiasSugeridas.Where(e => e.Escolhida).SumAsync(e => e.EconomiaMensal, ct);

        var situacao = new SituacaoFinanceira(
            decimal.Round(renda, 2), decimal.Round(custo, 2), decimal.Round(pagamentoDividas, 2), reserva,
            RendaVariavel: VinculosDeRendaVariavel.Contains(diagnostico.Vinculo),
            ContasAtrasadas: diagnostico.OutraDivida == "atrasadas",
            dividas, origem, economias);

        return new ContextoPlano(situacao, diagnostico, protecao.AbrirTextoLivre(diagnostico.TextoLivreProtegido), preferencias,
            referencia, dividasDb.ToDictionary(x => x.Divida.Id, x => x.Banco), perfil?.MesesAnalisados ?? 0, perfil);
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
