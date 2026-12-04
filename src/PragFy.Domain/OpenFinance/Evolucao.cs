using PragFy.Domain.Categorias;

namespace PragFy.Domain.OpenFinance;

/// <summary>
/// Um mês fechado, pelas mesmas contas do resumo do mês (regime de caixa).
/// Receitas é o que entrou; Despesas, os gastos fora as dívidas (contas da vida, serviços, transações e outros);
/// Dívidas, o que foi pago de fatura, parcelas, juros e tarifas; Investido, o que foi para a caixinha e os investimentos
/// menos o que voltou (negativo quando resgatou mais do que guardou).
/// </summary>
/// <param name="ReceitasPorCategoria">O que entrou, por categoria ("" = a classificar).</param>
/// <param name="GastosPorCategoria">Despesas e dívidas por categoria, somando a mesma categoria em destinos diferentes ("" = a classificar).</param>
public sealed record MesDaEvolucao(
    string Mes, decimal Receitas, decimal Despesas, decimal Dividas, decimal Investido,
    IReadOnlyList<TotalPorCategoria> ReceitasPorCategoria, IReadOnlyList<TotalPorCategoria> GastosPorCategoria);

public static class CalculoEvolucao
{
    /// <summary>
    /// Os meses de <paramref name="inicio"/> até antes de <paramref name="fim"/>, a partir do primeiro mês com alguma transação
    /// (antes disso o banco ainda não estava conectado, e o zero enganaria). Os meses sem movimento depois dele aparecem zerados.
    /// </summary>
    public static IReadOnlyList<MesDaEvolucao> Calcular(IEnumerable<Transacao> transacoes, DateOnly inicio, DateOnly fim, DateOnly hoje)
    {
        var porMes = transacoes
            .Where(t => t.Data >= inicio && t.Data < fim)
            .GroupBy(t => new DateOnly(t.Data.Year, t.Data.Month, 1))
            .ToDictionary(g => g.Key, g => g.ToList());
        if (porMes.Count == 0) return [];

        var meses = new List<MesDaEvolucao>();
        for (var mes = porMes.Keys.Min(); mes < fim; mes = mes.AddMonths(1))
            meses.Add(DoMes(mes, porMes.TryGetValue(mes, out var doMes) ? doMes : [], hoje));
        return meses;
    }

    private static MesDaEvolucao DoMes(DateOnly mes, IReadOnlyList<Transacao> transacoes, DateOnly hoje)
    {
        var r = CalculoResumoMensal.Calcular(transacoes, hoje);
        decimal Total(Destino d) => r.Destinos.Where(x => x.Destino == d).Sum(x => x.Total);
        var gastos = r.Destinos
            .Where(d => Destinos.DeGasto.Contains(d.Destino))
            .SelectMany(d => d.Categorias)
            .GroupBy(c => c.CategoriaId)
            .Select(g => new TotalPorCategoria(g.Key, g.Sum(c => c.Total)))
            .OrderByDescending(c => c.Total)
            .ToList();
        var dividas = Total(Destino.Dividas);
        var despesas = Destinos.DeGasto.Where(d => d != Destino.Dividas).Sum(Total);
        return new MesDaEvolucao(
            mes.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
            r.Entradas, despesas, dividas, r.Guardado, r.EntradasPorCategoria, gastos);
    }
}
