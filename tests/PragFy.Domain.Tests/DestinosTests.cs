using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;

namespace PragFy.Domain.Tests;

public class DestinosTests
{
    private static Transacao T(string descricao, Direcao direcao, decimal valor, string? categoria, int mes = 11, int dia = 10) =>
        CategorizacaoTests.Transacao(descricao, direcao, null, valor, categoria, new DateOnly(2026, mes, dia));

    private static decimal Total(IReadOnlyList<TotalPorDestino> destinos, Destino d) => destinos.Single(x => x.Destino == d).Total;

    [Theory]
    [InlineData("Compra no débito|BAR DA ESQUINA", CatalogoCategorias.Restaurantes, Destino.Transacoes)]
    [InlineData("Compra no débito|LOJA EXEMPLO", "vestuario", Destino.Transacoes)]
    [InlineData("Compra no débito|LOJA EXEMPLO", null, Destino.Transacoes)]                              // pendente, no débito
    [InlineData("Compra no débito|TED LANCHES", CatalogoCategorias.Restaurantes, Destino.Transacoes)]     // não é uma TED
    [InlineData("COMPRA CARTAO DEBITO MERCADO EXEMPLO", "mercado", Destino.Transacoes)]                  // o essencial no débito também
    [InlineData("Compra no débito via NuPay|iFood", CatalogoCategorias.DeliveryApp, Destino.Servicos)]   // serviço online fica
    [InlineData("Pagamento de boleto BAR DA ESQUINA", CatalogoCategorias.Restaurantes, Destino.Outros)]  // sem ser no débito
    [InlineData("Pagamento de fatura", CatalogoCategorias.FaturaCartao, Destino.Dividas)]
    public void O_destino_segue_como_o_dinheiro_saiu(string descricao, string? categoria, Destino destino)
    {
        var t = T(descricao, Direcao.Saida, 100, categoria);

        Assert.Equal(destino, Destinos.DaTransacao(t));
    }

    [Fact]
    public void Compra_no_cartao_nao_tem_destino_ate_a_fatura_ser_paga()
    {
        var noCartao = CategorizacaoTests.Transacao("IFD*IFOOD", Direcao.Saida, null, 50, CatalogoCategorias.DeliveryApp, noCartao: true);

        Assert.True(noCartao.NoCartao);
        Assert.Null(Destinos.DaTransacao(noCartao));
        Assert.False(CalculoResumoMensal.ContaNoMes(noCartao));
        Assert.Equal(TransferenciaEntrePessoas.Debito, T("Compra no débito|BAR DA ESQUINA", Direcao.Saida, 10, null).Meio);
        Assert.Equal(TransferenciaEntrePessoas.Debito, T("DEBITO VISA ELECTRON LOJA", Direcao.Saida, 10, null).Meio);
        Assert.Null(T("Pagamento de boleto", Direcao.Saida, 10, null).Meio);
    }

    [Fact]
    public void Toda_categoria_de_gasto_tem_um_destino()
    {
        foreach (var c in CatalogoCategorias.Categorias.Where(c => c.Tipo == TipoMovimento.Despesa))
            Assert.NotNull(Destinos.DoGrupo(c.GrupoId));
        Assert.Null(Destinos.DaCategoria("salario"));
        Assert.Null(Destinos.DaCategoria(CatalogoCategorias.FaturaCartao));
        Assert.Equal(Destino.ContasDaVida, Destinos.DaCategoria("mercado"));
        Assert.Equal(Destino.Outros, Destinos.DaCategoria("apostas"));
        Assert.Equal(Destino.Dividas, Destinos.DaCategoria("tarifas"));
        Assert.Equal(Destino.Transacoes, Destinos.DaCategoria(CatalogoCategorias.PixSaida));
        Assert.Equal(Destino.Transacoes, Destinos.DaCategoria(CatalogoCategorias.TedSaida));
        Assert.Null(Destinos.DaCategoria(CatalogoCategorias.PixEntrada));
    }

    [Fact]
    public void O_que_entrou_fecha_com_os_destinos_como_numa_planilha()
    {
        var resumo = CalculoResumoMensal.Calcular(
        [
            T("Salário", Direcao.Entrada, 5000, "salario"),
            T("Empréstimo pessoal", Direcao.Entrada, 2000, CatalogoCategorias.EmprestimoRecebido),
            T("Supermercado", Direcao.Saida, 1000, "mercado"),
            T("Lanchonete", Direcao.Saida, 300, "delivery"),
            T("Compra sem categoria", Direcao.Saida, 100, null),
            T("Parcela do empréstimo", Direcao.Saida, 500, "parcelas"),
            T("Aplicação caixinha", Direcao.Saida, 1000, CatalogoCategorias.Investimentos),
            T("Resgate caixinha", Direcao.Entrada, 200, CatalogoCategorias.Investimentos),
            T("Pagamento de fatura", Direcao.Saida, 800, CatalogoCategorias.FaturaCartao),
            T("Compra no débito|BAR EXEMPLO", Direcao.Saida, 120, CatalogoCategorias.Restaurantes),
            CategorizacaoTests.Transacao("IFD*IFOOD", Direcao.Saida, null, 90, CatalogoCategorias.DeliveryApp, new DateOnly(2026, 11, 10), noCartao: true),
        ], new DateOnly(2026, 11, 30));

        Assert.Equal(7000, resumo.Entradas);   // o empréstimo é entrada; o saldo dele está nas dívidas
        Assert.Equal((1000m, 200m), (resumo.Aplicado, resumo.Resgatado));
        var d = resumo.Destinos;
        Assert.Equal([Destino.ContasDaVida, Destino.Servicos, Destino.Transacoes, Destino.Outros, Destino.Dividas, Destino.Investido, Destino.FicouNaConta], d.Select(x => x.Destino));
        Assert.Equal(1000, Total(d, Destino.ContasDaVida));
        Assert.Equal(400, Total(d, Destino.Outros));
        Assert.Equal(120, Total(d, Destino.Transacoes));                 // o bar no débito
        Assert.Equal(0, Total(d, Destino.Servicos));                     // o iFood no cartão ainda não saiu da conta
        Assert.Equal(500 + 800, Total(d, Destino.Dividas));              // a parcela e o pagamento da fatura
        Assert.Equal(800, Total(d, Destino.Investido));
        Assert.Equal(7000 - 1000 - 400 - 120 - 1300 - 800, Total(d, Destino.FicouNaConta));
        Assert.Equal(7000, d.Sum(x => x.Total));
        Assert.Equal(14.3m, d[0].Percentual);
        // A compra ainda sem categoria aparece em Outros, com a categoria vazia
        Assert.Contains(d.Single(x => x.Destino == Destino.Outros).Categorias, c => c.CategoriaId == "" && c.Total == 100);
        Assert.Equal(["salario", CatalogoCategorias.EmprestimoRecebido], resumo.EntradasPorCategoria.Select(c => c.CategoriaId));
    }

    [Fact]
    public void Quando_sai_mais_do_que_entra_o_que_ficou_na_conta_e_negativo()
    {
        var resumo = CalculoResumoMensal.Calcular(
            [T("Salário", Direcao.Entrada, 1000, "salario"), T("Aluguel", Direcao.Saida, 1500, "moradia")], new DateOnly(2026, 11, 30));

        Assert.Equal(-500, Total(resumo.Destinos, Destino.FicouNaConta));
        Assert.Equal(-50, resumo.Destinos.Single(x => x.Destino == Destino.FicouNaConta).Percentual);
    }

    [Fact]
    public void O_mes_normal_usa_os_mesmos_destinos_e_sobra_o_mesmo_que_o_plano()
    {
        var meses = AnaliseDePadroes.MesesCompletos(new DateOnly(2026, 12, 3), 6, null);
        var transacoes = Enumerable.Range(6, 6).SelectMany(m => new[]
        {
            T("Salário", Direcao.Entrada, 4000, "salario", m),
            T("Aluguel", Direcao.Saida, 1200, "moradia", m),
            T("Parcela do empréstimo", Direcao.Saida, 450, "parcelas", m),
            T($"Restaurante {m}", Direcao.Saida, 200 + m * 10, "delivery", m),
            T($"Mercado {m}", Direcao.Saida, 600, "mercado", m),
        });

        var perfil = AnaliseDePadroes.Analisar(transacoes, meses);
        var d = perfil.Destinos;

        Assert.Equal(perfil.Renda, d.Sum(x => x.Total));
        var gasto = d.Where(x => Destinos.DeGasto.Contains(x.Destino)).Sum(x => x.Total);
        Assert.InRange(gasto - (perfil.CustoDeVida + perfil.ParcelasTipicas), -0.05m, 0.05m);
        Assert.Equal(450, Total(d, Destino.Dividas));
        // O aluguel é fixo; o mercado e o restaurante variam de descrição e entram pelo variável típico, repartido entre as categorias
        Assert.Contains(d[0].Categorias, c => c.CategoriaId == "moradia" && c.Total == 1200);
        Assert.Contains(d[0].Categorias, c => c.CategoriaId == "mercado");
        Assert.Contains(d.Single(x => x.Destino == Destino.Outros).Categorias, c => c.CategoriaId == "delivery");
        Assert.Equal(0, Total(d, Destino.Investido));
    }

    [Fact]
    public void Patrimonio_separa_o_guardado_do_investido_e_a_fatura_das_parcelas_futuras()
    {
        var conexao = Conexao.Criar("u1", new ItemExterno("item", "Banco", null, "UPDATED", null, null, null), Conexao.OrigemMeuPluggy, DateTimeOffset.UtcNow);
        Conta C(TipoConta tipo, decimal saldo) => Conta.Criar(conexao, new ContaExterna(Guid.NewGuid().ToString(), tipo, "Conta", null, saldo, null, null, null), DateTimeOffset.UtcNow);
        Investimento I(string tipo, string? subtipo, decimal saldo) =>
            Investimento.Criar(conexao, new InvestimentoExterno(Guid.NewGuid().ToString(), "Aplicação", tipo, subtipo, saldo, true), DateTimeOffset.UtcNow);

        var p = CalculoPatrimonio.Calcular(
            [C(TipoConta.Corrente, 3500), C(TipoConta.Poupanca, 500), C(TipoConta.Cartao, 1200)],
            [I("FIXED_INCOME", "CDB", 8000), I("FIXED_INCOME", "TREASURY", 2000), I("MUTUAL_FUND", null, 1000), I("EQUITY", "STOCK", 300)],
            [Divida.Criar(conexao, new DividaEncontrada("d1", TipoDivida.Emprestimo, "Crédito pessoal", 7000, 0.02m, 10), DateTimeOffset.UtcNow),
             Divida.Criar(conexao, new DividaEncontrada("d2", TipoDivida.CartaoRotativo, "Rotativo", 900, 0.12m, null), DateTimeOffset.UtcNow)],
            // A compra parcelada: a parcela de hoje já está na fatura; as duas de depois, não
            [T("Loja parcelada 1/3", Direcao.Saida, 150, null, 12, 3), T("Loja parcelada 2/3", Direcao.Saida, 150, null, 12, 16),
             T("Loja parcelada 3/3", Direcao.Saida, 150, null, 12, 31)],
            new DateOnly(2026, 12, 3));

        Assert.Equal(3500, p.NaConta);
        Assert.Equal(8500, p.Guardado);
        Assert.Equal(3300, p.Investido);
        Assert.Equal(1200, p.LimiteUsado);
        Assert.Equal(300, p.ParcelasFuturas);
        Assert.Equal(900, p.FaturaAtual);
        Assert.Equal("Crédito pessoal", Assert.Single(p.Dividas).Nome);   // o rotativo já está no limite usado do cartão
        Assert.Equal(8200, p.Deve);
    }
}
