using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Tests;

public class NormalizacaoDescricaoTests
{
    [Theory]
    [InlineData("PIX RECEBIDO J SILVA 21/11", "pix recebido j silva")]
    [InlineData("Pix recebido J Silva 05/12", "pix recebido j silva")]
    [InlineData("COMPRA DEB 2211 LOJA 04", "compra deb loja")]
    [InlineData("PAG*MP 8812 SÃO PAULO", "pag*mp sao paulo")]
    [InlineData("  Farmácia   Popular  ", "farmacia popular")]
    public void Chave_ignora_numeros_acentos_e_caixa(string descricao, string esperado)
    {
        Assert.Equal(esperado, NormalizacaoDescricao.Chave(descricao));
    }
}

public class CategorizacaoTests
{
    [Theory]
    [InlineData("Salary", Direcao.Entrada, "salario")]
    [InlineData("Groceries", Direcao.Saida, "mercado")]
    [InlineData("Gas stations", Direcao.Saida, "transporte")]
    [InlineData("Food delivery", Direcao.Saida, "delivery")]
    [InlineData("Gambling", Direcao.Saida, "apostas")]
    [InlineData("Bank fees", Direcao.Saida, "tarifas")]
    [InlineData("Interests charged", Direcao.Saida, "juros")]
    [InlineData("Credit card payment", Direcao.Saida, CatalogoCategorias.FaturaCartao)]
    [InlineData("Transfers - same ownership", Direcao.Entrada, CatalogoCategorias.EntreContas)]
    public void Mapeia_categorias_inequivocas_da_pluggy(string categoria, Direcao direcao, string esperado)
    {
        Assert.Equal(esperado, MapeamentoCategoriaAgregador.Mapear(categoria, direcao));
    }

    [Theory]
    [InlineData("Transfers", Direcao.Entrada)]       // Pix de terceiros: pode ser bico, venda, presente...
    [InlineData("Shopping", Direcao.Saida)]          // genérico demais
    [InlineData("Salary", Direcao.Saida)]            // sentido não combina
    [InlineData(null, Direcao.Saida)]
    public void O_que_e_ambiguo_fica_pendente(string? categoria, Direcao direcao)
    {
        Assert.Null(MapeamentoCategoriaAgregador.Mapear(categoria, direcao));
    }

    [Fact]
    public void Regra_do_usuario_vence_o_mapeamento_do_agregador()
    {
        var t = Transacao("PIX RECEBIDO J SILVA 21/11", Direcao.Entrada, "Salary");
        var regras = new Dictionary<(string, Direcao), string> { [("pix recebido j silva", Direcao.Entrada)] = "bicos" };

        Assert.Equal(("bicos", OrigemCategoria.Regra), Categorizador.Categorizar(t, regras));
        Assert.Equal(("salario", OrigemCategoria.Agregador), Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()));
    }

    [Fact]
    public void Categoria_escolhida_pelo_usuario_nao_e_sobrescrita_pela_sincronizacao()
    {
        var t = Transacao("Mercado do bairro", Direcao.Saida, "Groceries");
        t.ClassificarPeloUsuario("outros");
        t.AplicarCategoriaAutomatica("mercado", OrigemCategoria.Agregador);

        Assert.Equal("outros", t.CategoriaId);
        Assert.Equal(OrigemCategoria.Usuario, t.OrigemCategoria);
    }

    [Theory]
    [InlineData("salario", Direcao.Entrada, true)]
    [InlineData("salario", Direcao.Saida, false)]
    [InlineData("mercado", Direcao.Saida, true)]
    [InlineData("mercado", Direcao.Entrada, false)]
    [InlineData(CatalogoCategorias.EntreContas, Direcao.Entrada, true)]
    [InlineData(CatalogoCategorias.EntreContas, Direcao.Saida, true)]
    [InlineData("nao-existe", Direcao.Saida, false)]
    public void Categoria_precisa_combinar_com_o_sentido(string categoria, Direcao direcao, bool combina)
    {
        Assert.Equal(combina, Categorizador.CategoriaCombina(categoria, direcao));
    }

    internal static Transacao Transacao(string descricao, Direcao direcao, string? categoriaAgregador, decimal valor = 100m, string? categoriaId = null)
    {
        var conexao = Conexao.Criar("u1", new ItemExterno("item", "Banco", null, "UPDATED", null, null, null), Conexao.OrigemMeuPluggy, DateTimeOffset.UtcNow);
        var conta = Conta.Criar(conexao, new ContaExterna("c1", TipoConta.Corrente, "Conta", null, 0, null, null, null), DateTimeOffset.UtcNow);
        var t = Domain.OpenFinance.Transacao.Criar(conta,
            new TransacaoExterna(Guid.NewGuid().ToString(), new DateOnly(2026, 11, 20), descricao, null, valor, direcao, categoriaAgregador, null, true),
            DateTimeOffset.UtcNow);
        if (categoriaId is not null) t.ClassificarPeloUsuario(categoriaId);
        return t;
    }
}

public class IdentificacaoDividasTests
{
    [Fact]
    public void Emprestimo_com_saldo_vira_divida_e_quitado_nao()
    {
        var dividas = IdentificacaoDividas.DeEmprestimos(
        [
            new("l1", "Crediário Geladeira", "FINANCING", 1080m, 0.035m, 6),
            new("l2", "Empréstimo antigo", "LOAN", 0m, 0.04m, 0),
            new("l3", "Sem saldo informado", "LOAN", null, null, null),
        ]).ToList();

        var d = Assert.Single(dividas);
        Assert.Equal(TipoDivida.Financiamento, d.Tipo);
        Assert.Equal(1080m, d.Saldo);
        Assert.Equal(0.035m, d.TaxaMensal);
    }

    [Fact]
    public void Cheque_especial_em_uso_vira_divida()
    {
        var conta = new ContaExterna("c1", TipoConta.Corrente, "Conta", null, -480m, null, 480m, null);
        Assert.Equal(480m, IdentificacaoDividas.DeChequeEspecial(conta)!.Saldo);
        Assert.Null(IdentificacaoDividas.DeChequeEspecial(conta with { ChequeEspecialUsado = 0 }));
    }

    [Fact]
    public void Cartao_so_vira_divida_quando_a_ultima_fatura_vencida_teve_encargos_de_atraso()
    {
        var hoje = new DateOnly(2026, 11, 25);
        var cartao = new ContaExterna("k1", TipoConta.Cartao, "Visa", "1234", 3200m, 5000m, null, 200m);
        FaturaExterna Fatura(int dia, decimal encargos) => new($"f{dia}", new DateOnly(2026, 11, dia), 3000m, 200m, encargos);

        Assert.NotNull(IdentificacaoDividas.DeCartao(cartao, [Fatura(10, 416m), Fatura(30, 0)], hoje));
        Assert.Null(IdentificacaoDividas.DeCartao(cartao, [Fatura(10, 0)], hoje));
        Assert.Null(IdentificacaoDividas.DeCartao(cartao with { Saldo = 0 }, [Fatura(10, 416m)], hoje));
    }

    [Fact]
    public void Taxa_anual_vira_mensal_equivalente()
    {
        // 3% ao mês compostos = 42,58% ao ano
        Assert.Equal(0.03m, decimal.Round(IdentificacaoDividas.AnualParaMensal(0.425761m), 4));
    }
}

public class ResumoMensalTests
{
    [Fact]
    public void Transferencias_ficam_fora_e_pendentes_contam_pelo_sentido()
    {
        var t = CategorizacaoTests.Transacao;
        var resumo = CalculoResumoMensal.Calcular(
        [
            t("Salário", Direcao.Entrada, null, 1850m, "salario"),
            t("Pix J Silva", Direcao.Entrada, null, 150m),                          // pendente
            t("Mercado", Direcao.Saida, null, 260m, "mercado"),
            t("Aposta", Direcao.Saida, null, 40m, "apostas"),
            t("Pagamento fatura", Direcao.Saida, null, 900m, CatalogoCategorias.FaturaCartao),
            t("Resgate", Direcao.Entrada, null, 500m, CatalogoCategorias.Investimentos),
        ]);

        Assert.Equal(2000m, resumo.Entradas);
        Assert.Equal(300m, resumo.Saidas);
        Assert.Equal(1700m, resumo.Resultado);
        Assert.Equal(1, resumo.Pendentes);
        Assert.Equal(["mercado", "apostas"], resumo.SaidasPorCategoria.Select(c => c.CategoriaId));
    }
}
