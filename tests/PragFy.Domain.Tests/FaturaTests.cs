using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;

namespace PragFy.Domain.Tests;

public class FaturaTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 3);
    private static readonly Conexao Conexao = Conexao.Criar("u1", new ItemExterno("item", "Banco", null, "UPDATED", null, null, null), Conexao.OrigemMeuPluggy, DateTimeOffset.UtcNow);

    private static Conta Cartao(decimal saldo, DateOnly? fechamento = null, DateOnly? vencimento = null) =>
        Conta.Criar(Conexao, new ContaExterna("cartao", TipoConta.Cartao, "Cartão Teste", null, saldo, 5000m, null, null, fechamento, vencimento), DateTimeOffset.UtcNow);

    private static Transacao L(Conta cartao, string descricao, decimal valor, DateOnly data, string? categoria, Direcao direcao = Direcao.Saida)
    {
        var t = Transacao.Criar(cartao, new TransacaoExterna(Guid.NewGuid().ToString(), data, descricao, null, valor, direcao, null, null, true), DateTimeOffset.UtcNow);
        if (categoria is not null) t.ClassificarPeloUsuario(categoria);
        return t;
    }

    [Theory]
    [InlineData("Mercadolivre*Mercadol 6/10", 6, 10, "Mercadolivre*Mercadol")]
    [InlineData("LOJA EXEMPLO PARC 02/12", 2, 12, "LOJA EXEMPLO")]
    [InlineData("Loja Exemplo - Parcela 3/4", 3, 4, "Loja Exemplo")]
    public void Le_a_parcela_no_fim_da_descricao(string descricao, int numero, int total, string base_)
    {
        Assert.Equal(new Parcelamento(numero, total, base_), Parcelamento.Ler(descricao));
    }

    [Theory]
    [InlineData("Netflix.com")]
    [InlineData("Compra 1/1")]          // à vista
    [InlineData("Pagamento 13/12")]     // não é parcela
    public void Sem_parcela_nao_e_parcelado(string descricao) => Assert.Null(Parcelamento.Ler(descricao));

    [Fact]
    public void O_ciclo_vem_do_fechamento_do_banco_ou_e_estimado_pelas_faturas()
    {
        // O fechamento informado pode ser o da fatura passada: anda de mês em mês até a aberta
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 17)),
            CicloDaFatura.Proximo(new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 17), Hoje));
        // No dia do fechamento a fatura já fechou: a aberta é a do mês seguinte
        Assert.Equal((new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 10)),
            CicloDaFatura.Proximo(new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 10), Hoje));

        // Sem fechamento: a última fatura venceu em 17/11, então fechou uns 7 dias antes, e a aberta fecha em 10/12
        var faturas = new[] { new FaturaExterna("f1", new DateOnly(2026, 10, 17), 500m, null, 0), new FaturaExterna("f2", new DateOnly(2026, 11, 17), 400m, null, 0) };
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 17)), CicloDaFatura.EstimarPelasFaturas(faturas, Hoje));
        Assert.Null(CicloDaFatura.EstimarPelasFaturas([], Hoje));

        var semNada = CalculoFatura.Montar(Cartao(0), [], _ => null, Hoje);
        Assert.Equal((Hoje.AddDays(-30), Hoje, true), (semNada.Inicio, semNada.Fechamento, semNada.CicloEstimado));
    }

    [Fact]
    public void Entre_o_fechamento_e_o_vencimento_sem_pagar_a_fatura_atual_e_a_que_fechou()
    {
        // Fechou em 03/12 e vence em 10/12; hoje é 05/12 e ainda não pagou. O banco cobra 300 (a fechada) + 40 (já na próxima)
        var hoje = new DateOnly(2026, 12, 5);
        var cartao = Cartao(340m + 106.90m, new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 10));
        var streaming = L(cartao, "Serviço de vídeo", 24.90m, new DateOnly(2026, 11, 24), CatalogoCategorias.Streaming);
        var parcela = L(cartao, "Loja Online 2/3", 106.90m, new DateOnly(2026, 11, 16), "compras-online");
        var lanche = L(cartao, "Lanchonete Exemplo", 168.20m, new DateOnly(2026, 11, 5), "delivery");
        var proxima = L(cartao, "Livraria Exemplo", 40m, new DateOnly(2026, 12, 4), "outros");
        var futura = L(cartao, "Loja Online 3/3", 106.90m, new DateOnly(2026, 12, 16), "compras-online");
        var pagaAntes = L(cartao, "Pagamento recebido", 500m, new DateOnly(2026, 11, 10), CatalogoCategorias.FaturaCartao, Direcao.Entrada);
        List<Transacao> lancamentos = [streaming, parcela, lanche, proxima, futura, pagaAntes];

        var f = CalculoFatura.Montar(cartao, lancamentos, _ => null, hoje);
        Assert.True(f.Fechada);
        Assert.Equal((new DateOnly(2026, 11, 3), new DateOnly(2026, 12, 3), (DateOnly?)new DateOnly(2026, 12, 10)), (f.Inicio, f.Fechamento, f.Vencimento));
        Assert.Equal((300m, 40m, 0m), (f.FaturaAtual, f.NaProximaFatura, f.Outros));
        Assert.Equal([streaming.Id], f.Fixos.Select(l => l.TransacaoId));
        Assert.Equal([lanche.Id, parcela.Id], f.Compras.Select(l => l.TransacaoId));

        // Pagou (o cartão recebe o pagamento): volta a mostrar a aberta
        var paga = L(cartao, "Pagamento recebido", 300m, new DateOnly(2026, 12, 5), CatalogoCategorias.FaturaCartao, Direcao.Entrada);
        var aberta = CalculoFatura.Montar(Cartao(40m + 106.90m, new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 10)), [.. lancamentos, paga], _ => null, hoje);
        Assert.False(aberta.Fechada);
        Assert.Equal((new DateOnly(2027, 1, 3), 40m), (aberta.Fechamento, aberta.FaturaAtual));
        Assert.Equal([proxima.Id], aberta.Compras.Select(l => l.TransacaoId));

        // Venceu sem pagar: também volta para a aberta (a diferença aparece em outros)
        Assert.False(CalculoFatura.Montar(cartao, lancamentos, _ => null, new DateOnly(2026, 12, 11)).Fechada);
    }

    [Fact]
    public void A_fatura_separa_fixos_de_compras_e_mostra_as_parcelas_de_cada_compra()
    {
        // Fatura do ciclo: 44,90 + 110 + 106,90 + 250 − 30 = 481,80; parcelas futuras 5 × 106,90; e 100 de uma fatura anterior em aberto
        var cartao = Cartao(481.80m + 534.50m + 100m, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 17));
        DateOnly D(int mes, int dia) => new(mes >= 7 ? 2026 : 2027, mes, dia);
        // Como no Nubank, a parcela cai no dia do fechamento: a 5ª, em 10/11, é da fatura aberta.
        // A 1ª, a 2ª e a 3ª são de antes do histórico.
        var parcelas = Enumerable.Range(4, 7)
            .Select(n => L(cartao, $"MERCADOLIVRE*MERCADOL {n}/10", 106.90m, new DateOnly(2026, 10, 10).AddMonths(n - 4), CatalogoCategorias.ComprasOnline))
            .ToList();
        var lancamentos = new List<Transacao>(parcelas)
        {
            L(cartao, "NETFLIX.COM", 44.90m, D(11, 20), CatalogoCategorias.Streaming),
            L(cartao, "ANTHROPIC* CLAUDE SUB", 110m, D(11, 25), CatalogoCategorias.AppsEJogos),
            L(cartao, "LOJA EXEMPLO", 250m, D(12, 1), "outros"),
            L(cartao, "ESTORNO LOJA EXEMPLO", 30m, D(12, 2), "outrasrec", Direcao.Entrada),
            L(cartao, "Pagamento recebido", 900m, D(11, 15), CatalogoCategorias.FaturaCartao, Direcao.Entrada),   // não é lançamento
            L(cartao, "LOJA ANTIGA", 75m, D(11, 9), "outros"),                                                   // fatura passada
        };
        // O mês típico diz que o Claude e as parcelas do Mercado Livre se repetem todo mês
        Natureza? NaturezaDe(Transacao t) => t.Descricao.Contains("CLAUDE") || t.Descricao.Contains("MERCADOL") ? Natureza.Fixo : Natureza.Variavel;

        var f = CalculoFatura.Montar(cartao, lancamentos, NaturezaDe, Hoje);

        // Começa no dia do fechamento anterior: o que cai nele já é desta fatura
        Assert.Equal((new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 17), false),
            (f.Inicio, f.Fechamento, f.Vencimento, f.CicloEstimado));
        Assert.Equal(["ANTHROPIC* CLAUDE SUB", "NETFLIX.COM"], f.Fixos.Select(x => x.Descricao));   // streaming e o que é fixo
        Assert.Equal("Claude", f.Fixos[0].Servico);
        // A parcela se repete todo mês, mas é compra; o estorno desconta e fica no fim
        Assert.Equal(["LOJA EXEMPLO", "MERCADOLIVRE*MERCADOL 5/10", "ESTORNO LOJA EXEMPLO"], f.Compras.Select(x => x.Descricao));
        Assert.Equal((154.90m, 326.90m), (f.TotalFixos, f.TotalCompras));
        Assert.Equal((581.80m, 534.50m, 100m), (f.FaturaAtual, f.ParcelasFuturas, f.Outros));

        var p = f.Compras[1].Parcelas!;
        Assert.Equal((5, 10, 106.90m, 1069m, 5, 534.50m), (p.Atual, p.Total, p.ValorDaParcela, p.TotalDaCompra, p.Restantes, p.ValorRestante));
        Assert.Equal(Enumerable.Range(1, 10), p.Lista.Select(x => x.Numero));
        Assert.Equal(
            [SituacaoParcela.Paga, SituacaoParcela.Paga, SituacaoParcela.Paga, SituacaoParcela.Paga, SituacaoParcela.NestaFatura,
             SituacaoParcela.Proxima, SituacaoParcela.Proxima, SituacaoParcela.Proxima, SituacaoParcela.Proxima, SituacaoParcela.Proxima],
            p.Lista.Select(x => x.Situacao));
        // As que o banco não mandou têm a data estimada, mês a mês
        Assert.Equal((new DateOnly(2026, 7, 10), (Guid?)null), (p.Lista[0].Data, p.Lista[0].TransacaoId));
        Assert.Equal(parcelas[0].Id, p.Lista[3].TransacaoId);
        Assert.Null(f.Compras[0].Parcelas);
    }

    [Fact]
    public void O_pagamento_abre_a_fatura_que_ele_quitou_com_as_compras_por_categoria()
    {
        var cartao = Cartao(0, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 17));
        var lancamentos = new List<Transacao>
        {
            L(cartao, "LOJA ANTERIOR", 70m, new DateOnly(2026, 10, 9), "outros"),                                   // fatura de antes
            L(cartao, "LOJA EXEMPLO", 100m, new DateOnly(2026, 10, 10), "outros"),                                  // no dia do fechamento: já é desta
            L(cartao, "NETFLIX.COM", 44.90m, new DateOnly(2026, 10, 20), CatalogoCategorias.Streaming),
            L(cartao, "IFD*IFOOD", 55.10m, new DateOnly(2026, 11, 5), CatalogoCategorias.DeliveryApp),
            L(cartao, "LOJA SEGUINTE", 80m, new DateOnly(2026, 11, 10), "outros"),                                  // já é da próxima
        };
        var pagamento = CategorizacaoTests.Transacao("Pagamento de fatura", Direcao.Saida, null, 300m, CatalogoCategorias.FaturaCartao, new DateOnly(2026, 11, 17));

        var f = CalculoFatura.MontarPaga(cartao, lancamentos, pagamento, _ => Natureza.Variavel);

        Assert.Equal((new DateOnly(2026, 10, 10), new DateOnly(2026, 11, 10), (DateOnly?)new DateOnly(2026, 11, 17), (DateOnly?)new DateOnly(2026, 11, 17)),
            (f.Inicio, f.Fechamento, f.Vencimento, f.PagaEm));
        Assert.Equal(["NETFLIX.COM"], f.Fixos.Select(x => x.Descricao));
        Assert.Equal([("outros", 100m), (CatalogoCategorias.DeliveryApp, 55.10m)], f.ComprasPorCategoria.Select(g => (g.CategoriaId!, g.Total)));
        Assert.Equal("iFood", f.ComprasPorCategoria[1].Itens[0].Servico);
        // O valor pago tem 100 a mais que os lançamentos do ciclo
        Assert.Equal((300m, 100m), (f.FaturaAtual, f.Outros));
    }

    [Fact]
    public void O_emprestimo_mostra_o_que_falta_e_as_parcelas_pagas_no_extrato()
    {
        var divida = Divida.Criar(Conexao,
            new DividaEncontrada("e1", TipoDivida.Emprestimo, "Crédito pessoal", 10000m, 0.021m, 24, 520m)
            { DataContratacao = new DateOnly(2026, 6, 1), ValorContratado = 12000m, ParcelasTotal = 30, ParcelasPagas = 6 },
            DateTimeOffset.UtcNow);
        var transacoes = Enumerable.Range(0, 6)
            .Select(i => CategorizacaoTests.Transacao("Parcela Paga | Crédito pessoal", Direcao.Saida, null, 520m, "parcelas", new DateOnly(2026, 7, 3).AddMonths(i)))
            .Append(CategorizacaoTests.Transacao("Parcela do financiamento", Direcao.Saida, null, 900m, "parcelas", new DateOnly(2026, 11, 10)))
            .Append(CategorizacaoTests.Transacao("Parcela antiga", Direcao.Saida, null, 520m, "parcelas", new DateOnly(2026, 3, 3)))   // antes do contrato
            .ToList();

        var d = CalculoEmprestimo.Detalhar(divida, [divida], transacoes, Hoje);

        Assert.Equal(24 * 520m, d.FaltaPagar);
        Assert.Equal(6, d.ParcelasPagasNoExtrato.Count);
        Assert.Equal(new DateOnly(2026, 12, 3), d.ParcelasPagasNoExtrato[0].Data);
        Assert.Equal(new DateOnly(2028, 12, 3), d.TerminaEm);
        Assert.False(d.PodeMisturar);

        var outra = Divida.Criar(Conexao, new DividaEncontrada("e2", TipoDivida.Emprestimo, "Outro", 3000m, 0.03m, 10, 515m), DateTimeOffset.UtcNow);
        Assert.True(CalculoEmprestimo.Detalhar(divida, [divida, outra], transacoes, Hoje).PodeMisturar);
    }
}
