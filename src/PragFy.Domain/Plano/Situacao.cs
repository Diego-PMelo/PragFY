using PragFy.Domain.Fases;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Plano;

/// <summary>De onde vieram renda e gastos: das contas conectadas ou do que o usuário informou.</summary>
public enum OrigemDosNumeros
{
    OpenFinance = 1,
    Diagnostico = 2,
}

/// <summary>Uma dívida pronta para o plano: com taxa (do banco ou estimada pelo Bacen) e parcela mínima.</summary>
public sealed record DividaPlano(
    Guid Id,
    string Nome,
    TipoDivida Tipo,
    decimal Saldo,
    decimal TaxaMensal,
    bool TaxaEstimada,
    decimal ParcelaMinima)
{
    /// <summary>Rotativo, cheque especial ou juros a partir de 4% ao mês.</summary>
    public bool Cara => Tipo is TipoDivida.CartaoRotativo or TipoDivida.ChequeEspecial || TaxaMensal >= RegrasDoPlano.TaxaDividaCara;
}

/// <summary>Retrato do mês médio do usuário, montado a partir do Open Finance ou do diagnóstico.</summary>
public sealed record SituacaoFinanceira(
    decimal RendaMensal,
    decimal CustoDeVidaMensal,
    decimal PagamentoDividasMensal,
    decimal ReservaAtual,
    bool RendaVariavel,
    bool ContasAtrasadas,
    IReadOnlyList<DividaPlano> Dividas,
    OrigemDosNumeros Origem,
    decimal EconomiasEscolhidas = 0)
{
    /// <summary>Renda menos custo de vida e dívidas: negativo é o que faltou no mês.</summary>
    public decimal ResultadoMensal => RendaMensal - CustoDeVidaMensal - PagamentoDividasMensal;

    /// <summary>
    /// Quanto dá para pôr nas dívidas por mês: o que já vai para elas, o que sobra
    /// e as economias que o usuário escolheu fazer.
    /// </summary>
    public decimal CapacidadeParaDividas => Math.Max(0, RendaMensal - CustoDeVidaMensal + EconomiasEscolhidas);

    /// <summary>Quanto dá para guardar por mês: a sobra mais as economias escolhidas.</summary>
    public decimal GuardarPorMes => Math.Max(0, ResultadoMensal + EconomiasEscolhidas);

    public int MesesReservaMeta => RendaVariavel ? RegrasDoPlano.MesesReservaRendaVariavel : RegrasDoPlano.MesesReserva;
    public decimal MetaReserva => decimal.Round(CustoDeVidaMensal * MesesReservaMeta, 2);
    public decimal ColchaoMinimo => decimal.Round(CustoDeVidaMensal * RegrasDoPlano.MesesReserva, 2);
}

public sealed record FaseDeterminada(Fase Fase, string Motivo);

/// <summary>Os números fixos das regras, num lugar só.</summary>
public static class RegrasDoPlano
{
    /// <summary>Juros a partir de 4% ao mês contam como dívida cara (bem acima de consignado e financiamento).</summary>
    public const decimal TaxaDividaCara = 0.04m;

    public const int MesesReserva = 3;
    public const int MesesReservaRendaVariavel = 6;
    public const decimal ColchaoInicial = 500m;

    /// <summary>Na fase 3, enquanto a reserva não está completa, metade da sobra vai para ela.</summary>
    public const decimal ParteDaSobraParaReserva = 0.5m;

    /// <summary>Limite da simulação: depois disso, o plano é "mais de 4 anos".</summary>
    public const int MesesMaximosSimulacao = 48;

    /// <summary>Lei 14.690/2023: juros e encargos do rotativo e do parcelamento não passam de 100% da dívida.</summary>
    public const decimal TetoJurosRotativo = 1.0m;

    /// <summary>Taxas usadas quando nem o banco nem o Bacen informam (estimativas conservadoras).</summary>
    public static decimal TaxaPadrao(TipoDivida tipo) => tipo switch
    {
        TipoDivida.CartaoRotativo => 0.15m,
        TipoDivida.ChequeEspecial => 0.08m,
        TipoDivida.Emprestimo => 0.058m,
        TipoDivida.Financiamento => 0.025m,
        _ => 0.05m,
    };
}

public static class DeterminacaoFase
{
    public static FaseDeterminada Determinar(SituacaoFinanceira s)
    {
        var caras = s.Dividas.Where(d => d.Cara && d.Saldo > 0).ToList();
        if (caras.Count > 0)
            return new(Fase.SairDoVermelho,
                $"Você tem {caras.Count} {(caras.Count == 1 ? "dívida cara" : "dívidas caras")} ({string.Join(", ", caras.Select(d => d.Nome))}). Nenhum investimento rende o que esses juros cobram.");

        if (s.ContasAtrasadas)
            return new(Fase.SairDoVermelho, "Há contas atrasadas: colocar em dia evita multa, juros e corte do serviço.");

        if (s.ResultadoMensal < 0)
            return new(Fase.SairDoVermelho, "O dinheiro do mês não está fechando: a primeira meta é parar de faltar.");

        if (s.ReservaAtual < s.ColchaoMinimo)
            return new(Fase.CriarUmColchao, $"Sem dívidas caras, mas a reserva ainda não cobre {RegrasDoPlano.MesesReserva} meses de gastos. Sem ela, qualquer imprevisto vira dívida.");

        return new(Fase.FazerODinheiroCrescer, "Sem dívidas caras, com sobra e reserva: é hora de fazer o dinheiro crescer.");
    }
}
