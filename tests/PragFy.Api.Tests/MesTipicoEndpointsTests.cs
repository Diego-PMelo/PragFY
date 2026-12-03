using System.Net;
using System.Net.Http.Json;
using PragFy.Api.OpenFinance;
using PragFy.Api.Plano;
using PragFy.Domain.Categorias;
using PragFy.Domain.Fases;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;

namespace PragFy.Api.Tests;

/// <summary>Plano e extrato pelo mês típico: fixo, variável, fora do padrão e renda extra.</summary>
public class MesTipicoEndpointsTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private static readonly DateOnly EsteMes = new(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);

    /// <summary>
    /// Quatro meses completos com salário, luz e mercado todo mês; uma compra de móveis num mês só;
    /// férias no último; e uma caixinha. Neste mês, a luz já caiu.
    /// </summary>
    private async Task<HttpClient> ComHistoricoAsync(string email)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/diagnostico", new
        {
            vinculo = "clt", dependentes = "1", gastoGrande = "nao", outraDivida = "nao", investe = "nao",
            objetivos = new[] { "sairdividas" }, reacaoQueda = "venderia", experiencia = "nunca",
            rendaMensal = 3000m, custoDeVidaMensal = 1500m, reservaAtual = 0m, textoLivre = (string?)null,
        })).StatusCode);

        var itemId = Guid.NewGuid().ToString();
        var p = itemId[..8];
        var conta = new ContaExterna($"{p}-c", TipoConta.Corrente, "Conta corrente", "1", 2000m, null, null, null);
        var n = 0;
        TransacaoExterna T(DateOnly dia, string descricao, decimal valor, Direcao d, string? categoria) =>
            new($"{p}-{++n}", dia, descricao, descricao, valor, d, categoria, null, true);

        var transacoes = new List<TransacaoExterna>();
        for (var i = 4; i >= 1; i--)
        {
            var mes = EsteMes.AddMonths(-i);
            transacoes.Add(T(mes.AddDays(4), "Salário", 3000m, Direcao.Entrada, "Salary"));
            transacoes.Add(T(mes.AddDays(9), "Pagamento Celesc", 300m, Direcao.Saida, null));
            transacoes.Add(T(mes.AddDays(14), "Supermercado Bom Preço", 400m, Direcao.Saida, null));
        }
        transacoes.Add(T(EsteMes.AddMonths(-3).AddDays(20), "Loja de Móveis Casa Nova", 2400m, Direcao.Saida, "Shopping"));
        transacoes.Add(T(EsteMes.AddMonths(-1).AddDays(25), "Pagamento de férias", 2000m, Direcao.Entrada, "Salary"));
        transacoes.Add(T(EsteMes, "Pagamento Celesc", 310m, Direcao.Saida, null));

        var cenario = new CenarioItem { Item = new ItemExterno(itemId, "Banco Horizonte", "#ea580c", "UPDATED", "SUCCESS", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMonths(11)) };
        cenario.Contas.Add(conta);
        cenario.Transacoes[conta.Id] = transacoes;
        cenario.Investimentos.Add(new($"{p}-v", "Caixinha Reserva", "FIXED_INCOME", "CDB", 5000m, true));
        factory.OpenFinance.Itens[itemId] = cenario;
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).StatusCode);
        return client;
    }

    private static async Task<PlanoResposta> PlanoAsync(HttpClient c) => (await c.GetFromJsonAsync<PlanoResposta>("/api/plano", JsonTeste.Opcoes))!;

    private static async Task<ExtratoResposta> ExtratoAsync(HttpClient c) => (await c.GetFromJsonAsync<ExtratoResposta>("/api/transacoes", JsonTeste.Opcoes))!;

    [Fact]
    public async Task Plano_usa_o_mes_tipico_e_deixa_de_fora_a_renda_extra_e_o_que_fugiu_do_padrao()
    {
        var plano = await PlanoAsync(await ComHistoricoAsync("mes-tipico@pragfy.test"));
        var s = plano.Situacao;

        Assert.Equal((3000m, 700m), (s.RendaMensal, s.CustoDeVidaMensal));   // sem as férias e sem os móveis
        Assert.Equal(5000m, s.ReservaAtual);                                  // a caixinha é a reserva
        var c = s.Composicao!;
        Assert.True(c.PorPadroes);
        Assert.Equal(4, c.Meses);
        Assert.Equal((3000m, 700m, 0m), (c.RendaFixa, c.GastoFixo, c.GastoVariavel));
        Assert.Equal(["Pagamento Celesc", "Salário", "Supermercado Bom Preço"], c.Fixos.Select(f => f.Nome).Order());
        var moveis = Assert.Single(c.ForaDoPadrao);
        Assert.Equal(("Loja de Móveis Casa Nova", 2400m), (moveis.Nome, moveis.Valor));
        Assert.Equal(2000m, plano.RendaExtra!.Total);
        Assert.False(string.IsNullOrWhiteSpace(plano.RendaExtra.Sugestao));
        Assert.Equal(Fase.FazerODinheiroCrescer, plano.Fase);                 // sobra 2.300 e a reserva cobre 3 meses
    }

    [Fact]
    public async Task Extrato_marca_o_que_e_fixo_e_mostra_os_fixos_que_ainda_vem()
    {
        var client = await ComHistoricoAsync("fixos-do-mes@pragfy.test");

        var extrato = await ExtratoAsync(client);

        var luz = Assert.Single(extrato.Transacoes);
        Assert.Equal(Natureza.Fixo, luz.Natureza);
        Assert.Equal(700m, extrato.Fixos!.Esperado);
        Assert.Equal(("Pagamento Celesc", 310m), (extrato.Fixos.JaPagos.Single().Nome, extrato.Fixos.JaPago));
        var mercado = Assert.Single(extrato.Fixos.AindaVem);
        Assert.Equal(("Supermercado Bom Preço", 400m, 15), (mercado.Nome, mercado.Valor, mercado.Dia));
    }

    [Fact]
    public async Task Usuario_corrige_o_que_e_fixo_e_o_que_foi_so_desta_vez()
    {
        var client = await ComHistoricoAsync("natureza@pragfy.test");
        var luz = (await ExtratoAsync(client)).Transacoes.Single();

        // Luz é variável: sai dos fixos (vale para o grupo, inclusive os meses passados)
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/transacoes/{luz.Id}/natureza", new { natureza = "Variavel" })).StatusCode);
        var plano = await PlanoAsync(client);
        Assert.DoesNotContain(plano.Situacao.Composicao!.Fixos, f => f.Nome == "Pagamento Celesc");
        Assert.Equal(EscolhaNatureza.Variavel, (await client.GetFromJsonAsync<TransacaoDetalheResposta>($"/api/transacoes/{luz.Id}", JsonTeste.Opcoes))!.Escolha);

        // Só desta vez: fica fora do padrão
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/transacoes/{luz.Id}/natureza", new { natureza = "SoDestaVez" })).StatusCode);
        Assert.Equal(Natureza.ForaDoPadrao, (await ExtratoAsync(client)).Transacoes.Single().Natureza);

        // Volta ao automático: fixo de novo
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/transacoes/{luz.Id}/natureza", new { natureza = "Automatico" })).StatusCode);
        Assert.Equal(Natureza.Fixo, (await ExtratoAsync(client)).Transacoes.Single().Natureza);
        Assert.Contains((await PlanoAsync(client)).Situacao.Composicao!.Fixos, f => f.Nome == "Pagamento Celesc");
    }

    [Fact]
    public async Task Extrato_e_plano_dividem_o_dinheiro_pelos_mesmos_destinos()
    {
        var client = await ComHistoricoAsync("destinos@pragfy.test");

        // Mês real: só a luz saiu; sem entrada, a conta ficou 310 menor
        var extrato = await ExtratoAsync(client);
        Assert.Equal(Destino.ContasDaVida, extrato.Transacoes.Single().Destino);
        Assert.Equal(310m, extrato.Destinos.Single(d => d.Destino == Destino.ContasDaVida).Total);
        Assert.Equal(-310m, extrato.Destinos.Single(d => d.Destino == Destino.FicouNaConta).Total);
        Assert.Equal(extrato.Entradas + extrato.Emprestado, extrato.Destinos.Sum(d => d.Total));

        // Mês normal: entra 3.000, contas da vida 700 (luz e mercado), sobra 2.300
        var normal = (await PlanoAsync(client)).Situacao.Composicao!.Destinos;
        Assert.Equal(700m, normal.Single(d => d.Destino == Destino.ContasDaVida).Total);
        Assert.Equal(2300m, normal.Single(d => d.Destino == Destino.FicouNaConta).Total);
        Assert.Equal(76.7m, normal.Single(d => d.Destino == Destino.FicouNaConta).Percentual);
    }

    [Fact]
    public async Task Patrimonio_mostra_o_que_esta_na_conta_e_o_que_esta_guardado()
    {
        var client = await ComHistoricoAsync("patrimonio@pragfy.test");

        var p = (await client.GetFromJsonAsync<PatrimonioResposta>("/api/patrimonio", JsonTeste.Opcoes))!;

        Assert.Equal((2000m, 5000m, 0m, 0m), (p.NaConta, p.Guardado, p.Investido, p.Deve));
        Assert.True(p.TemInvestimentos);
        Assert.False(p.TemCartao);
        Assert.Empty(p.Dividas);
    }
}
