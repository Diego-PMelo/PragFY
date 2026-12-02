using System.Globalization;
using System.Text;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Plano;

/// <summary>Modalidades de crédito de pessoa física que o Banco Central publica (taxas por instituição).</summary>
public enum ModalidadeCredito
{
    CartaoRotativo = 1,
    CartaoParcelado = 2,
    ChequeEspecial = 3,
    PessoalNaoConsignado = 4,
    ConsignadoPrivado = 5,
    ConsignadoPublico = 6,
    ConsignadoInss = 7,
}

public sealed record TaxaInstituicao(string Instituicao, decimal TaxaMensal);

/// <summary>Taxas de uma modalidade: mediana do mercado e a de cada instituição (frações: 0,15 = 15% a.m.).</summary>
public sealed record TaxasModalidade(decimal Mediana, IReadOnlyList<TaxaInstituicao> PorInstituicao);

/// <summary>Taxas médias de mercado publicadas pelo Banco Central para um período.</summary>
public sealed record ReferenciaJuros(DateOnly Inicio, DateOnly Fim, IReadOnlyDictionary<ModalidadeCredito, TaxasModalidade> Modalidades)
{
    public decimal? Mediana(ModalidadeCredito m) => Modalidades.TryGetValue(m, out var t) ? t.Mediana : null;

    /// <summary>Taxa do banco do usuário na modalidade, casando o nome do conector com o da instituição.</summary>
    public TaxaInstituicao? DoBanco(ModalidadeCredito m, string? banco) =>
        banco is null || !Modalidades.TryGetValue(m, out var t) ? null : NomesDeBanco.Encontrar(banco, t.PorInstituicao);
}

/// <summary>Taxas de mercado (Banco Central). Pode ficar indisponível: o plano segue com estimativas.</summary>
public interface IJurosDeMercado
{
    Task<ReferenciaJuros?> ObterAsync(CancellationToken ct);
}

public sealed record AlternativaRenegociacao(string Nome, string ComoPedir, decimal TaxaMensal, int Parcelas, decimal ValorParcela, decimal TotalPago);

public sealed record SimulacaoRenegociacao(
    DividaPlano Divida,
    decimal? MedianaDoMercado,
    TaxaInstituicao? TaxaDoSeuBanco,
    IReadOnlyList<AlternativaRenegociacao> Alternativas,
    decimal ParcelaNaTaxaAtual,
    decimal? EconomiaComAMelhor,
    string Mensagem,
    DateOnly? ReferenciaInicio,
    DateOnly? ReferenciaFim);

public static class Renegociacao
{
    /// <summary>Prazo usado para comparar: o mesmo para a taxa atual e para as alternativas.</summary>
    public const int Parcelas = 18;

    public static ModalidadeCredito? Modalidade(TipoDivida tipo) => tipo switch
    {
        TipoDivida.CartaoRotativo => ModalidadeCredito.CartaoRotativo,
        TipoDivida.ChequeEspecial => ModalidadeCredito.ChequeEspecial,
        TipoDivida.Emprestimo => ModalidadeCredito.PessoalNaoConsignado,
        _ => null,
    };

    /// <param name="vinculo">Do diagnóstico: CLT e servidor podem ter consignado, que costuma ser o mais barato.</param>
    public static SimulacaoRenegociacao Simular(DividaPlano d, ReferenciaJuros? referencia, string? banco, string? vinculo)
    {
        var modalidade = Modalidade(d.Tipo);
        var mediana = modalidade is { } m ? referencia?.Mediana(m) : null;
        var doBanco = modalidade is { } mb ? referencia?.DoBanco(mb, banco) : null;

        var candidatas = new List<(string Nome, string Como, ModalidadeCredito Modalidade)>();
        if (d.Tipo == TipoDivida.CartaoRotativo)
            candidatas.Add(("Parcelar a fatura", "No app do cartão, troque o rotativo por parcelamento da fatura em parcelas fixas.", ModalidadeCredito.CartaoParcelado));
        if (d.Tipo is TipoDivida.CartaoRotativo or TipoDivida.ChequeEspecial)
            candidatas.Add(("Empréstimo pessoal para quitar", "Peça ao banco um empréstimo pessoal com parcelas fixas e use para quitar a dívida cara de uma vez.", ModalidadeCredito.PessoalNaoConsignado));
        if (vinculo == "clt")
            candidatas.Add(("Consignado (desconto em folha)", "Com carteira assinada, o consignado privado costuma ter os juros mais baixos. Confira se a empresa tem convênio.", ModalidadeCredito.ConsignadoPrivado));
        if (vinculo == "servidor")
            candidatas.Add(("Consignado (desconto em folha)", "Servidor público tem acesso ao consignado, normalmente o crédito mais barato.", ModalidadeCredito.ConsignadoPublico));

        var alternativas = candidatas
            .Select(c => (c, taxa: referencia?.Mediana(c.Modalidade)))
            .Where(x => x.taxa is { } t && t < d.TaxaMensal)
            .Select(x =>
            {
                var parcela = SimulacaoDividas.Parcela(d.Saldo, x.taxa!.Value, Parcelas);
                return new AlternativaRenegociacao(x.c.Nome, x.c.Como, x.taxa.Value, Parcelas, parcela, parcela * Parcelas);
            })
            .OrderBy(a => a.TaxaMensal)
            .ToList();

        var parcelaAtual = SimulacaoDividas.Parcela(d.Saldo, d.TaxaMensal, Parcelas);
        var melhor = alternativas.FirstOrDefault();
        var economia = melhor is null ? (decimal?)null : decimal.Round(parcelaAtual * Parcelas - melhor.TotalPago, 2);

        return new SimulacaoRenegociacao(d, mediana, doBanco, alternativas, parcelaAtual, economia,
            Mensagem(d, melhor), referencia?.Inicio, referencia?.Fim);
    }

    private static string Mensagem(DividaPlano d, AlternativaRenegociacao? melhor)
    {
        var br = CultureInfo.GetCultureInfo("pt-BR");
        var oQue = d.Tipo switch
        {
            TipoDivida.CartaoRotativo => "no cartão e estou no rotativo",
            TipoDivida.ChequeEspecial => "no cheque especial",
            _ => "em um empréstimo",
        };
        var ate = melhor is null ? "" : $" Consigo pagar até {(Math.Ceiling(melhor.ValorParcela / 10) * 10).ToString("C0", br)} por mês.";
        return $"Olá! Tenho uma dívida de {d.Saldo.ToString("C0", br)} {oQue}. Quero trocar por um parcelamento com juros menores.{ate} "
             + "Qual é o Custo Efetivo Total (CET) e o valor final do acordo?";
    }
}

/// <summary>Casa o nome do banco (como a Pluggy mostra) com o nome da instituição no Banco Central.</summary>
public static class NomesDeBanco
{
    private static readonly (string Conector, string Instituicao)[] Apelidos =
    [
        ("NUBANK", "NU FINANCEIRA"), ("NU PAGAMENTOS", "NU FINANCEIRA"),
        ("ITAU", "ITAU"), ("BANCO DO BRASIL", "BCO DO BRASIL"), ("CAIXA", "CAIXA ECONOMICA"),
        ("BRADESCO", "BCO BRADESCO"), ("SANTANDER", "SANTANDER"), ("INTER", "BANCO INTER"),
        ("C6", "BCO C6"), ("MERCADO PAGO", "MERCADO PAGO"), ("PICPAY", "PICPAY"), ("PAN", "BANCO PAN"),
        ("BTG", "BTG PACTUAL"), ("XP", "BCO XP"), ("SICOOB", "SICOOB"), ("SICREDI", "SICREDI"), ("NEON", "NEON"),
    ];

    public static TaxaInstituicao? Encontrar(string banco, IReadOnlyList<TaxaInstituicao> instituicoes)
    {
        var b = Normalizar(banco);
        foreach (var (conector, instituicao) in Apelidos)
        {
            if (!(" " + b + " ").Contains(" " + conector + " ")) continue;
            var achada = instituicoes.FirstOrDefault(i => Normalizar(i.Instituicao).Contains(instituicao));
            if (achada is not null) return achada;
        }
        // Genérico: compara sem o "Banco"/"BCO" do começo e o "S.A." do fim ("Banco Horizonte" ~ "BCO HORIZONTE S.A.")
        var nucleo = Nucleo(b);
        return nucleo.Length < 3
            ? null
            : instituicoes.FirstOrDefault(i => Nucleo(Normalizar(i.Instituicao)) == nucleo)
              ?? instituicoes.FirstOrDefault(i => (" " + Nucleo(Normalizar(i.Instituicao)) + " ").Contains(" " + nucleo + " "));
    }

    private static string Nucleo(string nome)
    {
        var partes = nome.Split(' ').ToList();
        while (partes.Count > 0 && partes[0] is "BANCO" or "BCO") partes.RemoveAt(0);
        while (partes.Count > 0 && partes[^1] is "S" or "A" or "SA" or "S/A") partes.RemoveAt(partes.Count - 1);
        return string.Join(' ', partes);
    }

    private static string Normalizar(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToUpperInvariant(c));
        return string.Join(' ', sb.ToString().Split([' ', '.', '-', ','], StringSplitOptions.RemoveEmptyEntries));
    }
}
