namespace PragFy.Domain.OpenFinance;

/// <summary>Dívida identificada nos dados do agregador, antes de virar um registro.</summary>
/// <param name="ParcelaMensal">Parcela de empréstimo ou pagamento mínimo do cartão, quando dá para saber.</param>
public sealed record DividaEncontrada(string IdExterno, TipoDivida Tipo, string Nome, decimal Saldo, decimal? TaxaMensal, int? ParcelasRestantes, decimal? ParcelaMensal = null)
{
    public DateOnly? DataContratacao { get; init; }
    public decimal? ValorContratado { get; init; }
    public int? ParcelasTotal { get; init; }
    public int? ParcelasPagas { get; init; }
}

/// <summary>Quando e por quanto um empréstimo foi contratado: o crédito dele na conta vira "Empréstimo".</summary>
public sealed record ContratoDeEmprestimo(DateOnly Data, decimal Valor)
{
    public const int DiasDeTolerancia = 3;

    /// <summary>O crédito costuma vir um pouco menor que o contratado: o IOF e as tarifas saem do valor.</summary>
    public const decimal ParteMinima = 0.9m;

    public bool Reconhece(Transacao t) =>
        t.Direcao == Direcao.Entrada
        && Math.Abs(t.Data.DayNumber - Data.DayNumber) <= DiasDeTolerancia
        && t.Valor <= Valor && t.Valor >= Valor * ParteMinima;
}

/// <summary>
/// Encontra as dívidas nos dados do Open Finance:
/// empréstimos e financiamentos, cheque especial em uso e cartão com encargos de atraso (rotativo).
/// </summary>
public static class IdentificacaoDividas
{
    public static IEnumerable<DividaEncontrada> DeEmprestimos(IEnumerable<EmprestimoExterno> emprestimos)
    {
        foreach (var e in emprestimos)
        {
            if (e.SaldoDevedor is not > 0) continue;   // quitado ou sem saldo informado

            var tipo = e.Tipo.ToUpperInvariant() switch
            {
                "FINANCING" => TipoDivida.Financiamento,
                "UNARRANGED_ACCOUNT_OVERDRAFT" => TipoDivida.ChequeEspecial,
                "LOAN" or "INVOICE_FINANCING" => TipoDivida.Emprestimo,
                _ => TipoDivida.Outra,
            };
            var parcela = e.ParcelasRestantes is > 0 && e.TaxaMensal is { } taxa
                ? Plano.SimulacaoDividas.Parcela(e.SaldoDevedor.Value, taxa, e.ParcelasRestantes.Value)
                : (decimal?)null;
            yield return new($"emprestimo:{e.Id}", tipo, e.Produto, e.SaldoDevedor.Value, e.TaxaMensal, e.ParcelasRestantes, parcela)
            {
                DataContratacao = e.DataContratacao,
                ValorContratado = e.ValorContratado,
                ParcelasTotal = e.ParcelasTotal,
                ParcelasPagas = e.ParcelasPagas,
            };
        }
    }

    public static DividaEncontrada? DeChequeEspecial(ContaExterna conta) =>
        conta.Tipo != TipoConta.Cartao && conta.ChequeEspecialUsado is > 0
            ? new($"cheque:{conta.Id}", TipoDivida.ChequeEspecial, $"Cheque especial · {conta.Nome}", conta.ChequeEspecialUsado.Value, null, null)
            : null;

    /// <summary>
    /// Cartão no rotativo: a última fatura vencida teve encargos de atraso.
    /// O saldo é o que está em aberto no cartão hoje.
    /// </summary>
    public static DividaEncontrada? DeCartao(ContaExterna cartao, IEnumerable<FaturaExterna> faturas, DateOnly hoje)
    {
        if (cartao.Tipo != TipoConta.Cartao || cartao.Saldo <= 0) return null;
        var ultimaVencida = faturas.Where(f => f.Vencimento <= hoje).OrderByDescending(f => f.Vencimento).FirstOrDefault();
        return ultimaVencida is { EncargosDeAtraso: > 0 }
            ? new($"cartao:{cartao.Id}", TipoDivida.CartaoRotativo, $"Cartão · {cartao.Nome}", cartao.Saldo, null, null, cartao.PagamentoMinimo)
            : null;
    }

    /// <summary>Converte taxa anual (fração) para mensal equivalente: (1 + a)^(1/12) − 1.</summary>
    public static decimal AnualParaMensal(decimal taxaAnual) =>
        decimal.Round((decimal)(Math.Pow(1 + (double)taxaAnual, 1.0 / 12) - 1), 6);
}
