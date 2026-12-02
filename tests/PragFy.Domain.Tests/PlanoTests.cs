using PragFy.Domain.Fases;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;

namespace PragFy.Domain.Tests;

public class DeterminacaoFaseTests
{
    internal static SituacaoFinanceira Situacao(
        decimal renda = 3000, decimal custo = 2000, decimal reserva = 0, IReadOnlyList<DividaPlano>? dividas = null,
        bool atrasadas = false, bool variavel = false, decimal pagamentoDividas = 0) =>
        new(renda, custo, pagamentoDividas, reserva, variavel, atrasadas, dividas ?? [], OrigemDosNumeros.Diagnostico);

    internal static DividaPlano Divida(string nome, TipoDivida tipo, decimal saldo, decimal taxa, decimal minimo = 0) =>
        new(Guid.NewGuid(), nome, tipo, saldo, taxa, false, minimo);

    [Fact]
    public void Divida_cara_coloca_na_fase_1()
    {
        var f = DeterminacaoFase.Determinar(Situacao(reserva: 50_000, dividas: [Divida("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m)]));
        Assert.Equal(Fase.SairDoVermelho, f.Fase);
        Assert.Contains("Cartão", f.Motivo);
    }

    [Fact]
    public void Financiamento_barato_nao_e_divida_cara()
    {
        var f = DeterminacaoFase.Determinar(Situacao(reserva: 50_000, dividas: [Divida("Carro", TipoDivida.Financiamento, 20_000, 0.018m)]));
        Assert.Equal(Fase.FazerODinheiroCrescer, f.Fase);
    }

    [Fact]
    public void Contas_atrasadas_ou_mes_no_negativo_tambem_sao_fase_1()
    {
        Assert.Equal(Fase.SairDoVermelho, DeterminacaoFase.Determinar(Situacao(atrasadas: true)).Fase);
        Assert.Equal(Fase.SairDoVermelho, DeterminacaoFase.Determinar(Situacao(renda: 2000, custo: 2100)).Fase);
    }

    [Fact]
    public void Sem_dividas_e_sem_3_meses_guardados_e_fase_2_e_com_eles_fase_3()
    {
        Assert.Equal(Fase.CriarUmColchao, DeterminacaoFase.Determinar(Situacao(reserva: 5_999)).Fase);
        Assert.Equal(Fase.FazerODinheiroCrescer, DeterminacaoFase.Determinar(Situacao(reserva: 6_000)).Fase);
    }

    [Fact]
    public void Renda_variavel_pede_reserva_de_6_meses()
    {
        Assert.Equal(6_000m, Situacao().MetaReserva);
        Assert.Equal(12_000m, Situacao(variavel: true).MetaReserva);
    }
}

public class SimulacaoDividasTests
{
    private static DividaPlano D(string n, TipoDivida t, decimal s, decimal taxa, decimal min = 0) => DeterminacaoFaseTests.Divida(n, t, s, taxa, min);

    [Fact]
    public void Sem_juros_quita_em_saldo_dividido_pelo_pagamento()
    {
        var r = SimulacaoDividas.Simular([D("A", TipoDivida.Outra, 1000, 0)], 100, EstrategiaQuitacao.MaiorJuros);
        Assert.Equal(10, r.Meses);
        Assert.Equal(0, r.JurosTotais);
    }

    [Fact]
    public void Pagando_a_parcela_price_quita_no_prazo_da_tabela()
    {
        var parcela = SimulacaoDividas.Parcela(1000, 0.10m, 10);
        Assert.Equal(162.75m, parcela);
        Assert.Equal(10, SimulacaoDividas.Simular([D("A", TipoDivida.Emprestimo, 1000, 0.10m)], parcela, EstrategiaQuitacao.MaiorJuros).Meses);
    }

    [Fact]
    public void Estrategia_define_a_ordem()
    {
        var cartao = D("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m);
        var cheque = D("Cheque", TipoDivida.ChequeEspecial, 480, 0.08m);
        var crediario = D("Crediário", TipoDivida.Financiamento, 1080, 0.035m, 180);

        var avalanche = SimulacaoDividas.Simular([cheque, crediario, cartao], 1000, EstrategiaQuitacao.MaiorJuros);
        var bolaDeNeve = SimulacaoDividas.Simular([cheque, crediario, cartao], 1000, EstrategiaQuitacao.MenorDivida);

        Assert.Equal(["Cartão", "Cheque", "Crediário"], avalanche.Ordem.Select(o => o.Nome));
        Assert.Equal(["Cheque", "Crediário", "Cartão"], bolaDeNeve.Ordem.Select(o => o.Nome));
        Assert.True(avalanche.JurosTotais <= bolaDeNeve.JurosTotais);
        Assert.Equal(1, bolaDeNeve.Ordem[0].QuitadaNoMes);   // a menor sai logo: motiva
    }

    [Fact]
    public void Extra_no_primeiro_mes_encurta_o_plano()
    {
        IReadOnlyList<DividaPlano> dividas = [D("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m), D("Cheque", TipoDivida.ChequeEspecial, 480, 0.08m)];
        var sem = SimulacaoDividas.Simular(dividas, 600, EstrategiaQuitacao.MaiorJuros);
        var com = SimulacaoDividas.Simular(dividas, 600, EstrategiaQuitacao.MaiorJuros, extraPrimeiroMes: 925);
        Assert.True(com.Meses < sem.Meses);
        Assert.True(com.JurosTotais < sem.JurosTotais);
    }

    [Fact]
    public void Pagamento_menor_que_os_juros_nunca_quita()
    {
        var r = SimulacaoDividas.Simular([D("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m)], 400, EstrategiaQuitacao.MaiorJuros);
        Assert.Null(r.Meses);
        Assert.Equal(RegrasDoPlano.MesesMaximosSimulacao + 1, r.SaldoPorMes.Count);
    }

    [Fact]
    public void So_o_minimo_no_rotativo_para_no_teto_de_100_por_cento()
    {
        var cartao = D("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m, 0);
        Assert.Equal(6400m, SimulacaoDividas.SoOMinimo(cartao, 12));

        var comMinimo = D("Cartão", TipoDivida.CartaoRotativo, 3200, 0.13m, 200);
        var em6 = SimulacaoDividas.SoOMinimo(comMinimo);
        Assert.True(em6 > 3200m && em6 < 6400m);   // cresce mesmo pagando o mínimo
    }
}

public class ReservaECarteiraTests
{
    [Fact]
    public void Metas_da_reserva_com_progresso_e_prazo()
    {
        var s = DeterminacaoFaseTests.Situacao(renda: 2270, custo: 2000, reserva: 300);
        var r = CalculoReserva.Calcular(s, 270);

        Assert.Equal([500m, 2000m, 6000m], r.Metas.Select(m => m.Valor));
        Assert.Equal([0.6m, 0.15m, 0.05m], r.Metas.Select(m => m.Progresso));
        Assert.Equal([1, 7, 22], r.Metas.Select(m => m.MesesParaChegar));
    }

    [Fact]
    public void Sem_sobra_nao_da_para_prever_o_prazo()
    {
        var r = CalculoReserva.Calcular(DeterminacaoFaseTests.Situacao(reserva: 0), 0);
        Assert.All(r.Metas, m => Assert.Null(m.MesesParaChegar));
    }

    [Theory]
    [InlineData("venderia", PerfilInvestidor.Conservador)]
    [InlineData("preocupado", PerfilInvestidor.Moderado)]
    [InlineData("tranquilo", PerfilInvestidor.Arrojado)]
    public void Perfil_vem_da_reacao_a_uma_queda(string reacao, PerfilInvestidor perfil)
    {
        Assert.Equal(perfil, CalculoCarteira.Perfil(reacao));
    }

    [Fact]
    public void Objetivo_de_medio_prazo_leva_5_pontos_para_a_renda_fixa()
    {
        var s = DeterminacaoFaseTests.Situacao(renda: 8700, custo: 3122, reserva: 20_000);
        var c = CalculoCarteira.Calcular(s, "preocupado", ["imovel", "aposentadoria"], "Tenho medo de investir errado.");

        Assert.Equal(PerfilInvestidor.Moderado, c.Perfil);
        Assert.Equal([55, 15, 18, 10, 2], c.Fatias.Select(f => f.Percentual));
        Assert.Equal(100, c.Fatias.Sum(f => f.Percentual));
        Assert.Equal(2, c.Ajustes.Count);   // médio prazo e medo
        Assert.Equal(0m, c.AporteReserva);  // reserva já completa
        Assert.Equal(5578m, c.AporteCarteira);
    }

    [Fact]
    public void Conservador_com_objetivo_de_medio_prazo_tambem_soma_100()
    {
        var c = CalculoCarteira.Calcular(DeterminacaoFaseTests.Situacao(reserva: 9000), "venderia", ["carro"], null);
        Assert.Equal(100, c.Fatias.Sum(f => f.Percentual));
        Assert.Equal(85, c.Fatias.Single(f => f.Classe.Id == "renda-fixa").Percentual);
    }

    [Fact]
    public void Enquanto_a_reserva_nao_esta_completa_metade_da_sobra_vai_para_ela()
    {
        var s = DeterminacaoFaseTests.Situacao(renda: 8700, custo: 3122, reserva: 10_000, variavel: true);   // meta: 6 meses
        var c = CalculoCarteira.Calcular(s, "preocupado", [], null);
        Assert.Equal(2789m, c.AporteReserva);
        Assert.Equal(2789m, c.AporteCarteira);
    }
}

public class RenegociacaoTests
{
    internal static ReferenciaJuros Referencia() => new(new DateOnly(2026, 11, 11), new DateOnly(2026, 11, 17),
        new Dictionary<ModalidadeCredito, TaxasModalidade>
        {
            [ModalidadeCredito.CartaoRotativo] = new(0.1511m, [new("NU FINANCEIRA S.A. SCFI", 0.12m), new("BCO BRADESCO S.A.", 0.16m)]),
            [ModalidadeCredito.CartaoParcelado] = new(0.0861m, []),
            [ModalidadeCredito.ChequeEspecial] = new(0.0812m, []),
            [ModalidadeCredito.PessoalNaoConsignado] = new(0.0581m, []),
            [ModalidadeCredito.ConsignadoPrivado] = new(0.0336m, []),
        });

    [Fact]
    public void Rotativo_compara_com_o_mercado_e_sugere_alternativas_mais_baratas()
    {
        var cartao = DeterminacaoFaseTests.Divida("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m);
        var r = Renegociacao.Simular(cartao, Referencia(), "Nubank", "clt");

        Assert.Equal(0.1511m, r.MedianaDoMercado);
        Assert.Equal(0.12m, r.TaxaDoSeuBanco!.TaxaMensal);
        Assert.Equal(["Consignado (desconto em folha)", "Empréstimo pessoal para quitar", "Parcelar a fatura"], r.Alternativas.Select(a => a.Nome));
        Assert.True(r.EconomiaComAMelhor > 0);
        Assert.Contains("CET", r.Mensagem);
        Assert.Contains("rotativo", r.Mensagem);
    }

    [Fact]
    public void Sem_carteira_assinada_nao_sugere_consignado()
    {
        var cartao = DeterminacaoFaseTests.Divida("Cartão", TipoDivida.CartaoRotativo, 3200, 0.15m);
        Assert.DoesNotContain(Renegociacao.Simular(cartao, Referencia(), null, "informal").Alternativas, a => a.Nome.StartsWith("Consignado"));
    }

    [Fact]
    public void So_sugere_o_que_e_mais_barato_que_a_taxa_atual()
    {
        var emprestimo = DeterminacaoFaseTests.Divida("Empréstimo", TipoDivida.Emprestimo, 2000, 0.03m);
        Assert.Empty(Renegociacao.Simular(emprestimo, Referencia(), null, "informal").Alternativas);
    }

    [Fact]
    public void Sem_dados_do_bacen_ainda_monta_a_mensagem()
    {
        var cheque = DeterminacaoFaseTests.Divida("Cheque", TipoDivida.ChequeEspecial, 480, 0.08m);
        var r = Renegociacao.Simular(cheque, null, null, "clt");
        Assert.Empty(r.Alternativas);
        Assert.Null(r.MedianaDoMercado);
        Assert.Contains("cheque especial", r.Mensagem);
    }

    [Theory]
    [InlineData("Nubank", "NU FINANCEIRA S.A. SCFI")]
    [InlineData("Banco do Brasil", "BCO DO BRASIL S.A.")]
    [InlineData("Itaú", "ITAÚ UNIBANCO S.A.")]
    [InlineData("Bradesco", "BCO BRADESCO S.A.")]
    public void Casa_o_nome_do_banco_da_pluggy_com_o_do_bacen(string banco, string instituicao)
    {
        var lista = new List<TaxaInstituicao> { new("BCO INDUSTRIAL DO BRASIL S.A.", 0.2m), new(instituicao, 0.1m) };
        Assert.Equal(instituicao, NomesDeBanco.Encontrar(banco, lista)?.Instituicao);
    }
}
