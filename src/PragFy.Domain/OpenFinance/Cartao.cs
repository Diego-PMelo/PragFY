using System.Text.RegularExpressions;
using PragFy.Domain.Categorias;
using PragFy.Domain.Plano;

namespace PragFy.Domain.OpenFinance;

/// <summary>A parcela que vem no fim da descrição: "Mercadolivre*Mercadol 6/10", "LOJA EXEMPLO PARC 02/12".</summary>
/// <param name="Base">A descrição sem a parcela, para juntar as parcelas da mesma compra.</param>
public sealed partial record Parcelamento(int Numero, int Total, string Base)
{
    public static Parcelamento? Ler(string descricao)
    {
        var m = ParcelaNoFim().Match(descricao);
        if (!m.Success) return null;
        var numero = int.Parse(m.Groups["n"].Value);
        var total = int.Parse(m.Groups["t"].Value);
        // "1/1" não é parcelado; "13/12" não é parcela (é data ou outra coisa)
        if (total < 2 || numero < 1 || numero > total || total > 72) return null;
        return new(numero, total, descricao[..m.Index].TrimEnd(' ', '-', '*'));
    }

    [GeneratedRegex(@"\s*(?:parc(?:ela)?\.?\s*)?(?<n>\d{1,2})\s*/\s*(?<t>\d{1,2})\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ParcelaNoFim();
}

public enum SituacaoParcela
{
    /// <summary>Numa fatura que já fechou.</summary>
    Paga = 1,

    /// <summary>Na fatura aberta.</summary>
    NestaFatura = 2,

    /// <summary>Numa das próximas faturas.</summary>
    Proxima = 3,
}

/// <param name="TransacaoId">Nulo quando o banco ainda não mandou essa parcela (a data é estimada).</param>
public sealed record ParcelaDaCompra(int Numero, DateOnly Data, decimal Valor, SituacaoParcela Situacao, Guid? TransacaoId);

/// <param name="Atual">A parcela que está nesta fatura.</param>
/// <param name="Restantes">Quantas vêm depois desta.</param>
public sealed record ParcelasDaCompra(
    int Atual, int Total, decimal ValorDaParcela, decimal TotalDaCompra, int Restantes, decimal ValorRestante, IReadOnlyList<ParcelaDaCompra> Lista);

/// <summary>Um lançamento da fatura. Estorno vem com <see cref="Direcao.Entrada"/> e desconta.</summary>
public sealed record LancamentoDaFatura(
    Guid TransacaoId, DateOnly Data, string Descricao, string? Servico, string? CategoriaId, decimal Valor, Direcao Direcao, ParcelasDaCompra? Parcelas);

/// <summary>As compras de uma categoria na fatura, com o total (o estorno desconta).</summary>
public sealed record ComprasDaCategoria(string? CategoriaId, decimal Total, IReadOnlyList<LancamentoDaFatura> Itens);

/// <summary>Uma fatura de um cartão (a aberta, ou uma que já foi paga), separada em fixos (assinaturas) e compras.</summary>
/// <param name="Fechamento">O dia em que a fatura fecha. O que cai nesse dia já é da próxima.</param>
/// <param name="FaturaAtual">Na aberta, como o banco informa (o limite usado sem as parcelas futuras); na paga, o valor pago.</param>
/// <param name="Outros">O que a fatura do banco tem além dos lançamentos do ciclo (fatura anterior em aberto, lançamento que o banco ainda não mandou).</param>
/// <param name="PagaEm">Quando a fatura foi paga; nulo na aberta.</param>
/// <param name="Fechada">A fatura já fechou e ainda não foi paga (entre o fechamento e o vencimento).</param>
/// <param name="NaProximaFatura">Com a fatura fechada: o que já caiu na próxima, que o banco soma no limite usado.</param>
public sealed record FaturaDetalhada(
    Guid ContaId, string Cartao, DateOnly Inicio, DateOnly Fechamento, DateOnly? Vencimento, bool CicloEstimado,
    decimal FaturaAtual, decimal ParcelasFuturas, IReadOnlyList<LancamentoDaFatura> Fixos, IReadOnlyList<LancamentoDaFatura> Compras, decimal Outros,
    DateOnly? PagaEm = null, bool Fechada = false, decimal NaProximaFatura = 0)
{
    public decimal TotalFixos => Fixos.Sum(Assinado);
    public decimal TotalCompras => Compras.Sum(Assinado);

    /// <summary>As compras agrupadas por categoria, da que mais pesou para a que menos pesou.</summary>
    public IReadOnlyList<ComprasDaCategoria> ComprasPorCategoria =>
        Compras.GroupBy(l => l.CategoriaId)
            .Select(g => new ComprasDaCategoria(g.Key, g.Sum(Assinado), g.ToList()))
            .OrderByDescending(g => g.Total)
            .ToList();

    private static decimal Assinado(LancamentoDaFatura l) => l.Direcao == Direcao.Saida ? l.Valor : -l.Valor;
}

public static class CicloDaFatura
{
    /// <summary>Dias entre o fechamento e o vencimento, quando só o vencimento é conhecido.</summary>
    public const int DiasAteVencer = 7;

    /// <summary>
    /// O fechamento da fatura aberta: o informado, andando de mês em mês até passar de hoje. No dia do fechamento a fatura
    /// já fechou: o que cai nesse dia é da próxima (o Nubank lança a parcela do mês no dia do fechamento).
    /// </summary>
    public static (DateOnly Fechamento, DateOnly? Vencimento)? Proximo(DateOnly? fechamento, DateOnly? vencimento, DateOnly hoje)
    {
        if (fechamento is { } f)
        {
            var meses = 0;
            while (f.AddMonths(meses) <= hoje) meses++;
            return (f.AddMonths(meses), vencimento?.AddMonths(meses));
        }
        return null;
    }

    /// <summary>Sem o fechamento do banco: a fatura fecha uns dias antes de vencer.</summary>
    public static (DateOnly Fechamento, DateOnly Vencimento)? EstimarPelasFaturas(IEnumerable<FaturaExterna> faturas, DateOnly hoje)
    {
        var ultima = faturas.Select(x => (DateOnly?)x.Vencimento).Max();
        if (ultima is not { } vencimento) return null;
        var p = Proximo(vencimento.AddDays(-DiasAteVencer), vencimento, hoje)!.Value;
        return (p.Fechamento, p.Vencimento!.Value);
    }
}

/// <summary>
/// Monta a fatura atual pelos lançamentos do cartão: o que é fixo todo mês (assinaturas) e o que é compra,
/// com as parcelas de cada compra parcelada. Entre o fechamento e o vencimento, enquanto não é paga, a atual é a que fechou
/// (é o valor que o banco cobra); depois do pagamento, a aberta.
/// </summary>
public static class CalculoFatura
{
    /// <param name="lancamentos">Todos os lançamentos do cartão (inclusive os de data futura, que são parcelas que ainda vão cair).</param>
    /// <param name="natureza">Fixo ou variável pelo mês típico; nulo quando não há padrões.</param>
    public static FaturaDetalhada Montar(Conta cartao, IReadOnlyList<Transacao> lancamentos, Func<Transacao, Natureza?> natureza, DateOnly hoje)
    {
        var ciclo = CicloDaFatura.Proximo(cartao.FechamentoFatura, cartao.VencimentoFatura, hoje);
        var fechamento = ciclo?.Fechamento ?? hoje;
        // O ciclo começa no dia do fechamento anterior (o que cai nele já é desta fatura) e vai até a véspera do próximo
        var inicio = ciclo is null ? hoje.AddDays(-30) : fechamento.AddMonths(-1);

        var validos = Validos(lancamentos);
        var futuras = Math.Max(0, validos.Where(t => t.Data > hoje).Sum(Assinado));
        var faturaAtual = Math.Max(0, cartao.Saldo - futuras);

        // A que fechou por último e ainda não venceu nem foi paga: o banco ainda cobra ela no limite usado
        if (ciclo is { } c)
        {
            var fechouEm = c.Fechamento.AddMonths(-1);
            var venceEm = c.Vencimento?.AddMonths(-1) ?? fechouEm.AddDays(CicloDaFatura.DiasAteVencer);
            var paga = lancamentos.Any(t => t.Direcao == Direcao.Entrada && t.CategoriaId == CatalogoCategorias.FaturaCartao && t.Data >= fechouEm);
            if (!paga && hoje <= venceEm)
            {
                var naProxima = validos.Where(t => t.Data >= fechouEm && t.Data <= hoje).Sum(Assinado);
                return MontarCiclo(cartao, validos, natureza, fechouEm.AddMonths(-1), fechouEm, hoje, Math.Max(0, faturaAtual - naProxima), futuras,
                    venceEm, cartao.FechamentoEstimado, pagaEm: null) with { Fechada = true, NaProximaFatura = naProxima };
            }
        }

        // Sem ciclo, os últimos 30 dias, com hoje
        return MontarCiclo(cartao, validos, natureza, inicio, ciclo is null ? hoje.AddDays(1) : fechamento, hoje, faturaAtual, futuras,
            ciclo?.Vencimento, cartao.FechamentoEstimado || ciclo is null, pagaEm: null) with { Fechamento = fechamento };
    }

    /// <summary>
    /// A fatura que um pagamento quitou: a que fechou por último até o dia do pagamento. Sem o fechamento do banco,
    /// conta que fechou uns dias antes (<see cref="CicloDaFatura.DiasAteVencer"/>), como quem paga no vencimento.
    /// </summary>
    public static FaturaDetalhada MontarPaga(Conta cartao, IReadOnlyList<Transacao> lancamentos, Transacao pagamento, Func<Transacao, Natureza?> natureza)
    {
        var pago = pagamento.Data;
        DateOnly fechamento;
        DateOnly? vencimento = null;
        if (cartao.FechamentoFatura is { } f)
        {
            // Anda de mês em mês até o último fechamento até o dia do pagamento
            var meses = 0;
            while (f.AddMonths(meses) > pago) meses--;
            while (f.AddMonths(meses + 1) <= pago) meses++;
            fechamento = f.AddMonths(meses);
            vencimento = cartao.VencimentoFatura?.AddMonths(meses);
        }
        else fechamento = pago.AddDays(-CicloDaFatura.DiasAteVencer);

        var inicio = fechamento.AddMonths(-1);
        return MontarCiclo(cartao, Validos(lancamentos), natureza, inicio, fechamento, fechamento.AddDays(-1), pagamento.Valor, 0,
            vencimento, cartao.FechamentoEstimado || cartao.FechamentoFatura is null, pagaEm: pago);
    }

    private static decimal Assinado(Transacao t) => t.Direcao == Direcao.Saida ? t.Valor : -t.Valor;

    /// <summary>Os lançamentos que contam: nem o pagamento da fatura, nem o que só mudou de lugar.</summary>
    private static List<Transacao> Validos(IReadOnlyList<Transacao> lancamentos) => lancamentos
        .Where(t => t.CategoriaId is null || CatalogoCategorias.Obter(t.CategoriaId)?.Tipo != TipoMovimento.Transferencia)
        .ToList();

    /// <param name="fechamento">O fim do ciclo, sem contar: o que cai nesse dia é da próxima fatura.</param>
    /// <param name="ate">O último dia com lançamentos nesta fatura (hoje, na aberta).</param>
    /// <param name="valorDoBanco">O valor da fatura para o banco, para mostrar a diferença em "outros".</param>
    private static FaturaDetalhada MontarCiclo(
        Conta cartao, List<Transacao> validos, Func<Transacao, Natureza?> natureza, DateOnly inicio, DateOnly fechamento, DateOnly ate,
        decimal valorDoBanco, decimal futuras, DateOnly? vencimento, bool estimado, DateOnly? pagaEm)
    {
        var hoje = ate;
        var doCiclo = validos.Where(t => t.Data >= inicio && t.Data < fechamento && t.Data <= ate).ToList();

        // As parcelas de cada compra: mesma descrição sem a parcela, mesmo total e mesmo valor
        var compras = validos
            .Select(t => (t, p: Parcelamento.Ler(t.DescricaoOriginal ?? t.Descricao)))
            .Where(x => x.p is not null)
            .GroupBy(x => (NormalizacaoDescricao.Chave(x.p!.Base), x.p!.Total, x.t.Valor))
            .ToDictionary(g => g.Key, g => g.ToList());

        LancamentoDaFatura Lancamento(Transacao t)
        {
            ParcelasDaCompra? parcelas = null;
            if (Parcelamento.Ler(t.DescricaoOriginal ?? t.Descricao) is { } p)
            {
                var conhecidas = compras[(NormalizacaoDescricao.Chave(p.Base), p.Total, t.Valor)]
                    .GroupBy(x => x.p!.Numero).ToDictionary(g => g.Key, g => g.First().t);
                var lista = Enumerable.Range(1, p.Total).Select(n =>
                {
                    var data = conhecidas.TryGetValue(n, out var x) ? x.Data : t.Data.AddMonths(n - p.Numero);
                    var situacao = data < inicio ? SituacaoParcela.Paga
                        : data < fechamento && data <= hoje ? SituacaoParcela.NestaFatura
                        : SituacaoParcela.Proxima;
                    return new ParcelaDaCompra(n, data, t.Valor, situacao, x?.Id);
                }).ToList();
                parcelas = new(p.Numero, p.Total, t.Valor, t.Valor * p.Total, p.Total - p.Numero, t.Valor * (p.Total - p.Numero), lista);
            }
            return new(t.Id, t.Data, t.DescricaoParaExibir, t.Servico, t.CategoriaId, t.Valor, t.Direcao, parcelas);
        }

        // Fixo: o que se repete todo mês (o mês típico diz) ou é streaming. Parcela nunca é fixo, mesmo caindo todo mês.
        bool EhFixo(Transacao t) =>
            t.Direcao == Direcao.Saida
            && Parcelamento.Ler(t.DescricaoOriginal ?? t.Descricao) is null
            && (natureza(t) == Natureza.Fixo || t.CategoriaId == CatalogoCategorias.Streaming);

        var fixos = doCiclo.Where(EhFixo).OrderByDescending(t => t.Valor).Select(Lancamento).ToList();
        var outras = doCiclo.Where(t => !EhFixo(t)).OrderByDescending(t => t.Direcao == Direcao.Saida).ThenByDescending(t => t.Valor).Select(Lancamento).ToList();

        var somaDoCiclo = fixos.Concat(outras).Sum(l => l.Direcao == Direcao.Saida ? l.Valor : -l.Valor);
        var diferenca = valorDoBanco - somaDoCiclo;
        return new(cartao.Id, cartao.Nome, inicio, fechamento, vencimento, estimado,
            valorDoBanco, futuras, fixos, outras, Math.Abs(diferenca) < 1 ? 0 : decimal.Round(diferenca, 2), pagaEm);
    }
}

/// <summary>O empréstimo em detalhe: as parcelas, o que falta pagar e as parcelas pagas que aparecem no extrato.</summary>
/// <param name="ParcelasPagasNoExtrato">Débitos de "Parcelas de dívidas" com o valor da parcela (até 2% de diferença).</param>
/// <param name="PodeMisturar">Outra dívida tem parcela parecida: a lista pode ter parcelas dela.</param>
/// <param name="TerminaEm">Mês da última parcela, contando a partir da última paga (ou de hoje).</param>
public sealed record DetalheDoEmprestimo(
    Divida Divida, decimal? FaltaPagar, DateOnly? TerminaEm, IReadOnlyList<Transacao> ParcelasPagasNoExtrato, bool PodeMisturar);

public static class CalculoEmprestimo
{
    public const decimal Tolerancia = 0.02m;

    public static DetalheDoEmprestimo Detalhar(Divida d, IEnumerable<Divida> outras, IEnumerable<Transacao> transacoes, DateOnly hoje)
    {
        bool Parecida(decimal valor, decimal parcela) => Math.Abs(valor - parcela) <= parcela * Tolerancia;

        var pagas = d.ParcelaMensal is { } parcela
            ? transacoes.Where(t => t.Direcao == Direcao.Saida && t.CategoriaId == "parcelas" && t.Data <= hoje
                                    && (d.DataContratacao is null || t.Data >= d.DataContratacao) && Parecida(t.Valor, parcela))
                        .OrderByDescending(t => t.Data).ToList()
            : [];
        var podeMisturar = d.ParcelaMensal is { } p && outras.Any(o => o.Id != d.Id && o.ParcelaMensal is { } q && Parecida(q, p));
        var faltaPagar = d.ParcelasRestantes is { } r && d.ParcelaMensal is { } v ? r * v : (decimal?)null;
        var termina = d.ParcelasRestantes is { } n and > 0
            ? (pagas.FirstOrDefault()?.Data ?? hoje).AddMonths(n)
            : (DateOnly?)null;
        return new(d, faltaPagar, termina, pagas, podeMisturar);
    }
}
