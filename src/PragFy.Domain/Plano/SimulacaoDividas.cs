using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Plano;

public enum EstrategiaQuitacao
{
    /// <summary>Avalanche: economiza mais em juros.</summary>
    MaiorJuros = 1,

    /// <summary>Bola de neve: a primeira quitação vem antes, o que motiva.</summary>
    MenorDivida = 2,
}

public sealed record QuitacaoDivida(Guid Id, string Nome, int Ordem, decimal SaldoInicial, decimal TaxaMensal, bool TaxaEstimada, int? QuitadaNoMes);

public sealed record ResultadoSimulacao(
    int? Meses,
    decimal PagamentoMensal,
    decimal JurosTotais,
    IReadOnlyList<decimal> SaldoPorMes,
    IReadOnlyList<QuitacaoDivida> Ordem);

/// <summary>
/// Simulação mês a mês da quitação (a mesma regra do protótipo): os juros entram no começo do mês;
/// o pagamento cobre primeiro as parcelas mínimas e o que sobra vai para a dívida da vez, na ordem da estratégia.
/// </summary>
public static class SimulacaoDividas
{
    private const decimal Quitada = 0.5m;

    /// <param name="extraPrimeiroMes">Dinheiro extra no 1º mês, como a 1ª parcela do 13º.</param>
    public static ResultadoSimulacao Simular(
        IReadOnlyList<DividaPlano> dividas, decimal pagamentoMensal, EstrategiaQuitacao estrategia, decimal extraPrimeiroMes = 0)
    {
        var saldos = dividas.ToDictionary(d => d.Id, d => d.Saldo);
        var ordem = (estrategia == EstrategiaQuitacao.MaiorJuros
                ? dividas.OrderByDescending(d => d.TaxaMensal).ThenBy(d => d.Saldo)
                : dividas.OrderBy(d => d.Saldo).ThenByDescending(d => d.TaxaMensal))
            .ToList();

        var serie = new List<decimal> { decimal.Round(saldos.Values.Sum(), 2) };
        var quitadaNoMes = new Dictionary<Guid, int>();
        var juros = 0m;

        for (var mes = 1; mes <= RegrasDoPlano.MesesMaximosSimulacao && saldos.Values.Any(s => s > Quitada); mes++)
        {
            foreach (var d in dividas.Where(d => saldos[d.Id] > 0))
            {
                var j = saldos[d.Id] * d.TaxaMensal;
                juros += j;
                saldos[d.Id] += j;
            }

            var disponivel = pagamentoMensal + (mes == 1 ? extraPrimeiroMes : 0);
            foreach (var d in ordem)          // 1º: as parcelas mínimas de todas
            {
                var p = Math.Min(Math.Min(d.ParcelaMinima, saldos[d.Id]), disponivel);
                saldos[d.Id] -= p;
                disponivel -= p;
            }
            foreach (var d in ordem)          // 2º: o resto vai para a dívida da vez
            {
                var p = Math.Min(saldos[d.Id], disponivel);
                saldos[d.Id] -= p;
                disponivel -= p;
            }

            foreach (var d in dividas.Where(d => saldos[d.Id] <= Quitada && !quitadaNoMes.ContainsKey(d.Id)))
            {
                saldos[d.Id] = 0;
                quitadaNoMes[d.Id] = mes;
            }
            serie.Add(decimal.Round(saldos.Values.Sum(), 2));
        }

        var todasQuitadas = saldos.Values.All(s => s <= Quitada);
        return new ResultadoSimulacao(
            todasQuitadas ? serie.Count - 1 : null,
            pagamentoMensal,
            decimal.Round(juros, 2),
            serie,
            ordem.Select((d, i) => new QuitacaoDivida(d.Id, d.Nome, i + 1, d.Saldo, d.TaxaMensal, d.TaxaEstimada,
                quitadaNoMes.TryGetValue(d.Id, out var m) ? m : null)).ToList());
    }

    /// <summary>
    /// Sem plano: pagando só o mínimo, quanto vira a dívida em <paramref name="meses"/> meses.
    /// Respeita o teto legal do rotativo (juros até 100% da dívida original).
    /// </summary>
    public static decimal SoOMinimo(DividaPlano d, int meses = 6)
    {
        var teto = d.Tipo == TipoDivida.CartaoRotativo ? d.Saldo * (1 + RegrasDoPlano.TetoJurosRotativo) : decimal.MaxValue;
        var saldo = d.Saldo;
        for (var i = 0; i < meses && saldo > 0; i++)
            saldo = Math.Min(saldo * (1 + d.TaxaMensal) - d.ParcelaMinima, teto);
        return decimal.Round(Math.Max(saldo, 0), 2);
    }

    /// <summary>Parcela fixa (tabela Price): PMT = PV·i / (1 − (1+i)^−n).</summary>
    public static decimal Parcela(decimal valor, decimal taxaMensal, int parcelas)
    {
        if (parcelas <= 0) throw new ArgumentOutOfRangeException(nameof(parcelas));
        if (taxaMensal == 0) return decimal.Round(valor / parcelas, 2);
        var i = (double)taxaMensal;
        return decimal.Round((decimal)((double)valor * i / (1 - Math.Pow(1 + i, -parcelas))), 2);
    }
}
