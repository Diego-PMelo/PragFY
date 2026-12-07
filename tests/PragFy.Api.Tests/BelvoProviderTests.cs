using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.OpenFinance.Belvo;

namespace PragFy.Api.Tests;

/// <summary>Provider da Belvo contra respostas gravadas no formato do OpenAPI oficial (sem rede).</summary>
public class BelvoProviderTests
{
    private sealed class Gravada(Dictionary<string, string> respostas) : HttpMessageHandler
    {
        public List<string> Chamadas { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            var caminho = req.RequestUri!.PathAndQuery;
            Chamadas.Add(caminho);
            return Task.FromResult(respostas.TryGetValue(caminho, out var json)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private static (BelvoProvider Provider, Gravada Belvo) Criar(Dictionary<string, string> respostas, string? secretId = "id")
    {
        var gravada = new Gravada(respostas);
        var opcoes = Options.Create(new OpcoesBelvo { SecretId = secretId, SecretPassword = "senha" });
        var cliente = new ClienteBelvo(new HttpClient(gravada) { BaseAddress = new Uri("https://sandbox.belvo.com") }, opcoes);
        return (new BelvoProvider(cliente, opcoes), gravada);
    }

    private static BelvoTransacao Transacao(string tipo = "OUTFLOW", string? status = "PROCESSED", string? descricao = "Compra", decimal valor = 10m) =>
        new("t1", new BelvoRefConta("c1"), "2026-11-03", valor, tipo, status, descricao, null, null, null, new BelvoLoja("Loja Ficticia"));

    [Fact]
    public void Transacao_traz_o_sentido_pelo_tipo_e_o_valor_positivo()
    {
        var entrada = BelvoProvider.Converter(Transacao("INFLOW", valor: 1200m));
        var saida = BelvoProvider.Converter(Transacao(status: "PENDING", descricao: " ", valor: -35.9m));

        Assert.Equal((Direcao.Entrada, 1200m, true), (entrada.Direcao, entrada.Valor, entrada.Confirmada));
        Assert.Equal((Direcao.Saida, 35.9m, false), (saida.Direcao, saida.Valor, saida.Confirmada));
        Assert.Equal(new DateOnly(2026, 11, 3), saida.Data);
        Assert.Equal("Loja Ficticia", saida.Descricao);   // sem descrição, vale o nome da loja
    }

    [Theory]
    [InlineData("Transport & Travel", "Gas", "Gas station")]
    [InlineData("Food & Groceries", "Groceries", "Groceries")]
    [InlineData("Bills & Utilities", "Other", "Utilities")]
    [InlineData("Credits & Loans", "Instalment", "Loan")]
    [InlineData("Unknown", null, null)]
    [InlineData(null, null, null)]
    public void Categoria_usa_a_subcategoria_no_vocabulario_do_dominio(string? categoria, string? sub, string? esperada) =>
        Assert.Equal(esperada, BelvoProvider.Categoria(categoria, sub));

    [Theory]
    [InlineData("PIX", TransferenciaEntrePessoas.Pix)]
    [InlineData("TRANSFERENCIA_MESMA_INSTITUICAO", TransferenciaEntrePessoas.Ted)]
    [InlineData("CARTAO", TransferenciaEntrePessoas.Debito)]
    [InlineData(null, null)]
    public void Meio_de_pagamento(string? operacao, string? esperado) => Assert.Equal(esperado, BelvoProvider.Meio(operacao));

    [Theory]
    [InlineData("valid", "UPDATED")]
    [InlineData("invalid", "LOGIN_ERROR")]
    [InlineData("token_required", "LOGIN_ERROR")]
    [InlineData("unconfirmed", "UPDATING")]
    public void Status_do_link(string status, string esperado) => Assert.Equal(esperado, BelvoProvider.StatusDoLink(status));

    [Fact]
    public void Investimentos_e_taxas_no_formato_do_dominio()
    {
        Assert.Equal(("FIXED_INCOME", "CDB"), BelvoProvider.TipoDoInvestimento("FIXED_INCOME_BANKING", "cdb"));
        Assert.Equal(("FIXED_INCOME", "TREASURY"), BelvoProvider.TipoDoInvestimento("TREASURY_BOND", "LTN"));
        Assert.Equal(("MUTUAL_FUND", null), BelvoProvider.TipoDoInvestimento("INVESTMENT_FUND", "Fundo"));

        Assert.Equal(0.03m, BelvoProvider.TaxaMensal([new("PRE_FIXADO", new BelvoDadosDaTaxa("MONTHLY", 0.03m))]));
        var anual = BelvoProvider.TaxaMensal([new("PRE_FIXADO", new BelvoDadosDaTaxa("YEARLY", 0.4258m))])!.Value;
        Assert.InRange(anual, 0.0299m, 0.0301m);
        Assert.Null(BelvoProvider.TaxaMensal([]));
    }

    [Fact]
    public async Task Contas_seguem_as_paginas_e_separam_os_emprestimos()
    {
        var (provider, belvo) = Criar(new()
        {
            ["/api/accounts/?link=L1&page_size=1000"] = """
                {"count":3,"next":"https://sandbox.belvo.com/api/accounts/?link=L1&page=2&page_size=1000","results":[
                  {"id":"c1","link":"L1","category":"CHECKING_ACCOUNT","name":"Conta","balance":{"current":900.5},"overdraft":{"used":120}}
                ]}
                """,
            ["/api/accounts/?link=L1&page=2&page_size=1000"] = """
                {"count":3,"next":null,"results":[
                  {"id":"c2","link":"L1","category":"CREDIT_CARD","name":"Cartao","balance":{"current":300},"credit_data":{"credit_limit":2000,"minimum_payment":45}},
                  {"id":"e1","link":"L1","category":"LOAN_ACCOUNT","name":"Credito pessoal","loan_data":{"contract_amount":5000,"outstanding_balance":3200,
                   "interest_rates":[{"type":"PRE_FIXADO","interest_rate_data":{"type":"MONTHLY","pre_fixed_rate":0.025}}],
                   "number_of_installments_total":24,"number_of_installments_outstanding":15,"number_of_installments_paid":9,"contract_start_date":"2026-01-10"}}
                ]}
                """,
        });

        var contas = await provider.ListarContasAsync("L1", CancellationToken.None);
        var emprestimos = await provider.ListarEmprestimosAsync("L1", CancellationToken.None);

        Assert.Equal([TipoConta.Corrente, TipoConta.Cartao], contas.Select(c => c.Tipo));
        Assert.Equal(120m, contas[0].ChequeEspecialUsado);
        Assert.Equal(2000m, contas[1].LimiteCredito);
        var emprestimo = Assert.Single(emprestimos);
        Assert.Equal(("LOAN", 3200m, 0.025m, 15, new DateOnly(2026, 1, 10)),
            (emprestimo.Tipo, emprestimo.SaldoDevedor, emprestimo.TaxaMensal, emprestimo.ParcelasRestantes, emprestimo.DataContratacao));
        Assert.Equal(2, belvo.Chamadas.Count);   // as contas vêm uma vez só por sincronização
    }

    [Fact]
    public async Task Proxima_pagina_de_outro_endereco_nao_e_seguida()
    {
        var (provider, belvo) = Criar(new()
        {
            ["/api/accounts/?link=L1&page_size=1000"] = """
                {"count":2,"next":"https://outro.site/api/accounts/?page=2","results":[{"id":"c1","link":"L1","category":"SAVINGS_ACCOUNT"}]}
                """,
        });

        var contas = await provider.ListarContasAsync("L1", CancellationToken.None);

        Assert.Equal("Poupança", Assert.Single(contas).Nome);
        Assert.Single(belvo.Chamadas);
    }

    [Fact]
    public async Task Sem_as_chaves_a_Belvo_fica_indisponivel_e_link_apagado_nao_e_erro()
    {
        var (semChaves, _) = Criar([], secretId: null);
        Assert.False(await semChaves.ConfiguradoAsync(CancellationToken.None));
        await Assert.ThrowsAsync<OpenFinanceIndisponivelException>(() => semChaves.ListarContasAsync("L1", CancellationToken.None));

        var (provider, _) = Criar([]);
        Assert.Null(await provider.ObterItemAsync("nao-existe", CancellationToken.None));
        await provider.RemoverItemAsync("nao-existe", CancellationToken.None);   // 404 conta como apagado
    }
}
