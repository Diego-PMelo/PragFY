using System.Net;
using System.Net.Http.Json;
using PragFy.Api.Plano;
using PragFy.Domain.Fases;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Infrastructure.Bacen;

namespace PragFy.Api.Tests;

public class PlanoEndpointsTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    /// <summary>Um dia do mês passado: entra na média dos últimos meses completos.</summary>
    private static readonly DateOnly MesPassado = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-1).AddDays(9);

    private static object Diagnostico(decimal renda, decimal custo, decimal reserva, string reacao = "venderia", string[]? objetivos = null, string vinculo = "clt") => new
    {
        vinculo, dependentes = "1", gastoGrande = "nao", outraDivida = "nao", investe = "nao",
        objetivos = objetivos ?? ["sairdividas"], reacaoQueda = reacao, experiencia = "nunca",
        rendaMensal = renda, custoDeVidaMensal = custo, reservaAtual = reserva, textoLivre = (string?)null,
    };

    private async Task<HttpClient> UsuarioAsync(string email, object diagnostico)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/diagnostico", diagnostico)).StatusCode);
        return client;
    }

    private async Task<HttpClient> MariaComOpenFinanceAsync(string email)
    {
        var client = await UsuarioAsync(email, Diagnostico(2350, 2105, 0));
        var itemId = Guid.NewGuid().ToString();
        factory.OpenFinance.CenarioMaria(itemId, MesPassado);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).StatusCode);
        return client;
    }

    private static async Task<PlanoResposta> PlanoAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<PlanoResposta>("/api/plano", JsonTeste.Opcoes))!;

    [Fact]
    public async Task Sem_diagnostico_nao_ha_plano()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "sem-diag@pragfy.test");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/plano")).StatusCode);
    }

    [Fact]
    public async Task Com_dividas_caras_o_plano_e_sair_do_vermelho_com_os_numeros_do_open_finance()
    {
        var plano = await PlanoAsync(await MariaComOpenFinanceAsync("plano-maria@pragfy.test"));

        Assert.Equal(Fase.SairDoVermelho, plano.Fase);
        Assert.Equal(OrigemDosNumeros.OpenFinance, plano.Situacao.Origem);
        Assert.Equal(2350m, plano.Situacao.RendaMensal);            // salário + 2 Pix (o pagamento da fatura não conta)
        Assert.Equal(1240m, plano.Situacao.CustoDeVidaMensal);      // mercado, aposta e o pagamento da fatura (as compras do cartão entram por ele)

        var d = plano.Dividas!;
        Assert.Equal(3200m + 480m + 1080m, d.TotalDividas);
        Assert.Equal(["CartaoRotativo", "ChequeEspecial", "Financiamento"], d.Dividas.Select(x => x.Tipo.ToString()));
        var cheque = d.Dividas.Single(x => x.Tipo == TipoDivida.ChequeEspecial);
        Assert.True(cheque.TaxaEstimada);                           // o banco não informou: veio do Bacen
        Assert.Equal(0.0812m, cheque.TaxaMensal);
        Assert.NotNull(d.Meses);
        Assert.Single(d.SoOMinimo);
        Assert.Null(plano.Carteira);
    }

    [Fact]
    public async Task Preferencias_mudam_a_ordem_e_o_extra_encurta_o_plano()
    {
        var client = await MariaComOpenFinanceAsync("preferencias@pragfy.test");

        var r = await client.PutAsJsonAsync("/api/plano/preferencias",
            new { estrategia = "MenorDivida", usarExtra = true, valorExtra = 925m, pagamentoMensal = 800m });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var d = (await PlanoAsync(client)).Dividas!;
        Assert.Equal(TipoDivida.ChequeEspecial, d.Dividas[0].Tipo);   // a menor primeiro
        Assert.Equal(800m, d.PagamentoMensal);
        Assert.Equal(925m, d.Extra);
        Assert.True(d.Meses < d.MesesSemOExtra);
    }

    [Fact]
    public async Task Renegociar_compara_com_o_mercado_e_com_o_proprio_banco()
    {
        var client = await MariaComOpenFinanceAsync("renegociar@pragfy.test");
        var cartao = (await PlanoAsync(client)).Dividas!.Dividas.Single(x => x.Tipo == TipoDivida.CartaoRotativo);

        var r = await client.GetFromJsonAsync<SimulacaoRenegociacao>($"/api/dividas/{cartao.Id}/renegociar", JsonTeste.Opcoes);

        Assert.Equal(0.1511m, r!.MedianaDoMercado);
        Assert.Equal("BCO HORIZONTE S.A.", r.TaxaDoSeuBanco?.Instituicao);
        Assert.Equal("Consignado (desconto em folha)", r.Alternativas[0].Nome);
        Assert.All(r.Alternativas, a => Assert.True(a.TaxaMensal < r.Divida.TaxaMensal));
        Assert.True(r.EconomiaComAMelhor > 0);

        var outro = await UsuarioAsync("outro-reneg@pragfy.test", Diagnostico(3000, 2000, 0));
        Assert.Equal(HttpStatusCode.NotFound, (await outro.GetAsync($"/api/dividas/{cartao.Id}/renegociar")).StatusCode);
    }

    [Fact]
    public async Task Sem_dividas_e_sem_reserva_o_plano_e_o_colchao()
    {
        var plano = await PlanoAsync(await UsuarioAsync("ana@pragfy.test", Diagnostico(3100, 3040, 150, "preocupado", ["reserva", "estudos"])));

        Assert.Equal(Fase.CriarUmColchao, plano.Fase);
        Assert.Equal(OrigemDosNumeros.Diagnostico, plano.Situacao.Origem);
        Assert.Equal(60m, plano.Reserva!.GuardarPorMes);
        Assert.Equal(["Colchão inicial", "1 mês de gastos", "Reserva completa"], plano.Reserva.Metas.Select(m => m.Nome));
        Assert.Equal(6, plano.Reserva.Metas[0].MesesParaChegar);   // faltam R$ 350, guardando R$ 60
        Assert.Null(plano.Dividas);
    }

    [Fact]
    public async Task Com_reserva_completa_o_plano_e_a_carteira_por_proporcao()
    {
        var plano = await PlanoAsync(await UsuarioAsync("diego@pragfy.test",
            Diagnostico(8700, 3122, 20_000, "preocupado", ["imovel", "aposentadoria"])));

        Assert.Equal(Fase.FazerODinheiroCrescer, plano.Fase);
        Assert.Equal(PerfilInvestidor.Moderado, plano.Carteira!.Perfil);
        Assert.Equal([55, 15, 18, 10, 2], plano.Carteira.Fatias.Select(f => f.Percentual));
        Assert.Equal(5578m, plano.Carteira.AporteCarteira);
    }

    [Fact]
    public async Task Referencia_de_juros_mostra_as_medianas_do_bacen()
    {
        var r = await factory.CreateClient().GetFromJsonAsync<ReferenciaJurosResposta>("/api/juros/referencia", JsonTeste.Opcoes);
        Assert.Equal(0.1511m, r!.Medianas[ModalidadeCredito.CartaoRotativo]);
    }

    [Fact]
    public void Referencia_do_bacen_e_montada_com_medianas_por_modalidade()
    {
        var r = JurosBacen.Montar("2026-11-11", "2026-11-17",
        [
            ("Cartão de crédito - rotativo total - Prefixado", "BANCO A", 15.11m),
            ("Cartão de crédito - rotativo total - Prefixado", "BANCO B", 12.00m),
            ("Cartão de crédito - rotativo total - Prefixado", "BANCO C", 18.00m),
            ("Cheque especial - Prefixado", "BANCO A", 8.12m),
            ("Financiamento imobiliário com taxas de mercado - Prefixado", "BANCO A", 1.0m),   // fora do PragFy
        ]);

        Assert.Equal(0.1511m, r!.Mediana(ModalidadeCredito.CartaoRotativo));
        Assert.Equal(0.0812m, r.Mediana(ModalidadeCredito.ChequeEspecial));
        Assert.Null(r.Mediana(ModalidadeCredito.ConsignadoInss));
        Assert.Equal(new DateOnly(2026, 11, 17), r.Fim);
        Assert.Equal(0.125m, JurosBacen.Mediana([0.10m, 0.15m]));
    }
}
