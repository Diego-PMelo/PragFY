using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;

namespace PragFy.Domain.Tests;

public class ValidacaoIATests
{
    private static readonly IReadOnlyList<GastoDaCategoria> Gastos =
    [
        new("delivery", "Delivery e lanches", "ajustavel", 140m, 3, ["Lanche"]),
        new("apostas", "Apostas", "risco", 120m, 2, ["Site de apostas"]),
        new("mercado", "Mercado", "essencial", 480m, 4, ["Atacarejo"]),
        new("tarifas", "Tarifas bancárias", "custo-dinheiro", 35m, 1, ["Tarifa"]),
        new("parcelas", "Parcelas de dívidas", "divida", 380m, 2, ["Crediário"]),
    ];

    private static EconomiaProposta P(string categoria, decimal economia, string titulo = "Economizar") =>
        new(categoria, titulo, "Detalhe.", economia, Dificuldade.Medio);

    [Fact]
    public void Economia_nunca_passa_do_gasto_real_da_categoria()
    {
        var e = Assert.Single(ValidacaoIA.Economias([P("delivery", 500m)], Gastos));
        Assert.Equal(140m, e.ValorAtual);
        Assert.Equal(140m, e.EconomiaMensal);
    }

    [Fact]
    public void Essencial_parcelas_receita_e_categoria_sem_gasto_sao_descartados()
    {
        var validas = ValidacaoIA.Economias(
            [P("mercado", 50), P("parcelas", 100), P("salario", 100), P("lazer", 30), P("nao-existe", 10), P("apostas", 120), P("tarifas", 35)],
            Gastos);
        Assert.Equal(["apostas", "tarifas"], validas.Select(v => v.CategoriaId));
    }

    [Fact]
    public void Uma_sugestao_por_categoria_e_sem_economias_de_centavos()
    {
        var validas = ValidacaoIA.Economias([P("delivery", 70, "Primeira"), P("delivery", 100, "Segunda"), P("tarifas", 0.4m)], Gastos);
        var e = Assert.Single(validas);
        Assert.Equal("Primeira", e.Titulo);
    }

    [Fact]
    public void Categoria_sugerida_precisa_combinar_com_o_sentido_e_com_uma_transacao_pedida()
    {
        var entrada = new TransacaoParaIA(Guid.NewGuid(), "PIX RECEBIDO J SILVA", 150, Direcao.Entrada, "Transfers", "2026-11-21");
        var saida = new TransacaoParaIA(Guid.NewGuid(), "LOJA 04", 89, Direcao.Saida, "Shopping", "2026-11-20");

        var validas = ValidacaoIA.Categorias(
        [
            new(entrada.Id, "bicos", "Já recebeu dele outras vezes."),
            new(saida.Id, "salario", "Errado: saída não é receita."),
            new(Guid.NewGuid(), "vestuario", "Transação que não foi pedida."),
        ], [entrada, saida]);

        var s = Assert.Single(validas);
        Assert.Equal(entrada.Id, s.TransacaoId);
    }

    [Theory]
    [InlineData("PIX ENVIADO CPF 123.456.789-00", "PIX ENVIADO CPF •••")]
    [InlineData("TED CONTA 12345-6 AG 0001", "TED CONTA ••• AG 0001")]
    [InlineData("COMPRA CARTAO 4111 1111 1111 1111", "COMPRA CARTAO •••")]
    [InlineData("Pix recebido J Silva 21/11", "Pix recebido J Silva 21/11")]
    public void Mascara_numeros_longos_antes_de_mandar_para_a_ia(string texto, string esperado)
    {
        Assert.Equal(esperado, ValidacaoIA.Mascarar(texto));
    }

    [Fact]
    public void Corta_textos_longos_com_reticencias()
    {
        Assert.Equal("abc", ValidacaoIA.Cortar("  abc  ", 10));
        Assert.Equal("abcd…", ValidacaoIA.Cortar("abcdefghij", 5));
    }
}

public class EconomiasNoPlanoTests
{
    [Fact]
    public void Economias_escolhidas_aumentam_o_que_vai_para_as_dividas_e_para_a_reserva()
    {
        var sem = DeterminacaoFaseTests.Situacao(renda: 2350, custo: 1635, pagamentoDividas: 418);
        var com = sem with { EconomiasEscolhidas = 325 };

        Assert.Equal(715m, sem.CapacidadeParaDividas);
        Assert.Equal(1040m, com.CapacidadeParaDividas);
        Assert.Equal(297m, sem.GuardarPorMes);
        Assert.Equal(622m, com.GuardarPorMes);
        Assert.Equal(sem.ResultadoMensal, com.ResultadoMensal);   // o resultado real não muda até a economia acontecer
    }

    [Fact]
    public void Custo_estimado_usa_o_preco_do_opus_e_metade_no_lote()
    {
        // 1 milhão de tokens de entrada e 100 mil de saída: US$ 4 + US$ 2
        Assert.Equal(6m, PrecoModelo.Opus55.CustoEmDolares(1_000_000, 100_000, 0, 0, emLote: false));
        Assert.Equal(3m, PrecoModelo.Opus55.CustoEmDolares(1_000_000, 100_000, 0, 0, emLote: true));
    }
}
