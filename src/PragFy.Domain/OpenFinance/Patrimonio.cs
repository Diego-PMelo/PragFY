namespace PragFy.Domain.OpenFinance;

/// <summary>O que o usuário tem e o que deve: na conta, guardado, investido, o cartão e as dívidas.</summary>
/// <param name="NaConta">Saldo das contas correntes.</param>
/// <param name="Guardado">Poupança, caixinhas e renda fixa bancária (CDB, LCI, LCA): o dinheiro para imprevistos.</param>
/// <param name="Investido">O resto: Tesouro, fundos, ações, previdência.</param>
/// <param name="LimiteUsado">
/// Quanto do limite dos cartões está usado, como o banco informa: a fatura e as parcelas que ainda vão cair nas próximas.
/// </param>
/// <param name="ParcelasFuturas">Parte do limite usado que são parcelas lançadas com data futura (ainda não estão na fatura).</param>
/// <param name="Dividas">Empréstimos, financiamentos e outras dívidas, sem o rotativo, que já está no limite usado do cartão.</param>
public sealed record Patrimonio(
    decimal NaConta, decimal Guardado, decimal Investido, decimal LimiteUsado, decimal ParcelasFuturas, IReadOnlyList<Divida> Dividas)
{
    /// <summary>A fatura: o limite usado sem as parcelas futuras.</summary>
    public decimal FaturaAtual => LimiteUsado - ParcelasFuturas;

    public decimal TotalDasDividas => Dividas.Sum(d => d.Saldo);

    /// <summary>Tudo o que deve: o limite usado do cartão (com as parcelas futuras) e as dívidas.</summary>
    public decimal Deve => LimiteUsado + TotalDasDividas;
}

public static class CalculoPatrimonio
{
    // Renda fixa que não é de banco, ou costuma ter prazo longo: conta como investido
    private static readonly HashSet<string> RendaFixaDeInvestimento = ["TREASURY", "DEBENTURES", "DEBENTURE", "CRI", "CRA"];

    /// <summary>Caixinha, CDB, LCI, LCA: dinheiro guardado. Tesouro, fundos, ações, previdência: investido.</summary>
    public static bool EhGuardado(string tipo, string? subtipo) =>
        string.Equals(tipo, "FIXED_INCOME", StringComparison.OrdinalIgnoreCase)
        && (subtipo is null || !RendaFixaDeInvestimento.Contains(subtipo.ToUpperInvariant()));

    /// <param name="lancamentosNoCartao">Transações das contas de cartão; as que têm data depois de <paramref name="hoje"/> são parcelas futuras.</param>
    public static Patrimonio Calcular(
        IEnumerable<Conta> contas, IEnumerable<Investimento> investimentos, IEnumerable<Divida> dividas,
        IEnumerable<Transacao> lancamentosNoCartao, DateOnly hoje)
    {
        var c = contas.ToList();
        var i = investimentos.ToList();
        var limiteUsado = Math.Max(0, c.Where(x => x.Tipo == TipoConta.Cartao).Sum(x => x.Saldo));
        var futuras = lancamentosNoCartao.Where(t => t.Data > hoje).Sum(t => t.Direcao == Direcao.Saida ? t.Valor : -t.Valor);
        return new Patrimonio(
            c.Where(x => x.Tipo == TipoConta.Corrente).Sum(x => x.Saldo),
            c.Where(x => x.Tipo == TipoConta.Poupanca).Sum(x => x.Saldo) + i.Where(x => EhGuardado(x.Tipo, x.Subtipo)).Sum(x => x.Saldo),
            i.Where(x => !EhGuardado(x.Tipo, x.Subtipo)).Sum(x => x.Saldo),
            limiteUsado,
            Math.Clamp(futuras, 0, limiteUsado),
            dividas.Where(d => d.Tipo != TipoDivida.CartaoRotativo && d.Saldo > 0).OrderByDescending(d => d.Saldo).ToList());
    }
}
