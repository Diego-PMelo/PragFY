using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.OpenFinance.Pluggy;

namespace PragFy.Api.Tests;

/// <summary>Cliente da Pluggy contra respostas gravadas no formato do OpenAPI oficial (sem rede).</summary>
public class ClientePluggyTests
{
    private sealed class PluggyGravada : HttpMessageHandler
    {
        public List<string> Chamadas { get; } = [];
        public int Auths { get; private set; }
        public bool RecusarProximaComo401 { get; set; }
        public Dictionary<string, string> Respostas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            var caminho = req.RequestUri!.PathAndQuery;
            Chamadas.Add($"{req.Method} {caminho}");

            if (caminho == "/auth")
            {
                Auths++;
                var corpo = await req.Content!.ReadAsStringAsync(ct);
                return corpo.Contains("\"clientSecret\":\"certo\"")
                    ? Json($$"""{"apiKey":"chave-{{Auths}}"}""")
                    : new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            Assert.StartsWith("chave-", req.Headers.GetValues("X-API-KEY").Single());
            if (RecusarProximaComo401)
            {
                RecusarProximaComo401 = false;
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }
            return Respostas.TryGetValue(caminho, out var json) ? Json(json) : new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    private static (MeuPluggyProvider Provider, PluggyGravada Pluggy) Criar(string secret = "certo")
    {
        var pluggy = new PluggyGravada();
        var opcoes = Options.Create(new OpcoesPluggy { ClientId = "id", ClientSecret = secret });
        var cliente = new ClientePluggy(new HttpClient(pluggy) { BaseAddress = new Uri("https://api.pluggy.ai") }, opcoes, new ChaveApiPluggy(), TimeProvider.System);
        return (new MeuPluggyProvider(cliente, opcoes), pluggy);
    }

    [Fact]
    public async Task Autentica_uma_vez_e_reaproveita_a_api_key()
    {
        var (provider, pluggy) = Criar();
        pluggy.Respostas["/items/abc"] = """{"id":"abc","status":"UPDATED","executionStatus":"SUCCESS","connector":{"name":"Nubank","primaryColor":"820AD1"},"consentExpiresAt":"2027-11-30T00:00:00.000Z"}""";

        var item = await provider.ObterItemAsync("abc", default);
        await provider.ObterItemAsync("abc", default);

        Assert.Equal("Nubank", item!.Banco);
        Assert.Equal(new DateTimeOffset(2027, 11, 30, 0, 0, 0, TimeSpan.Zero), item.AutorizacaoExpiraEm);
        Assert.Equal(1, pluggy.Auths);
    }

    [Fact]
    public async Task Api_key_recusada_e_renovada_uma_vez()
    {
        var (provider, pluggy) = Criar();
        pluggy.Respostas["/items/abc"] = """{"id":"abc","status":"UPDATED"}""";
        await provider.ObterItemAsync("abc", default);

        pluggy.RecusarProximaComo401 = true;
        Assert.NotNull(await provider.ObterItemAsync("abc", default));
        Assert.Equal(2, pluggy.Auths);
    }

    [Fact]
    public async Task Item_inexistente_vira_nulo()
    {
        var (provider, _) = Criar();
        Assert.Null(await provider.ObterItemAsync("nao-existe", default));
    }

    [Fact]
    public async Task Credenciais_erradas_ou_ausentes_explicam_o_problema()
    {
        var erradas = await Assert.ThrowsAsync<OpenFinanceIndisponivelException>(() => Criar("errado").Provider.ObterItemAsync("abc", default));
        Assert.Contains("180 dias", erradas.Message);

        var opcoes = Options.Create(new OpcoesPluggy());
        var semCredenciais = new MeuPluggyProvider(
            new ClientePluggy(new HttpClient(new PluggyGravada()) { BaseAddress = new Uri("https://api.pluggy.ai") }, opcoes, new ChaveApiPluggy(), TimeProvider.System), opcoes);
        Assert.False(semCredenciais.Configurado);
        var ausentes = await Assert.ThrowsAsync<OpenFinanceIndisponivelException>(() => semCredenciais.ObterItemAsync("abc", default));
        Assert.Contains("dotnet user-secrets", ausentes.Message);
    }

    [Fact]
    public async Task Transacoes_seguem_o_cursor_next_e_normalizam_sentido_valor_e_data()
    {
        var (provider, pluggy) = Criar();
        pluggy.Respostas["/v2/transactions?accountId=c1&dateFrom=2026-11-01"] = """
            {"results":[{"id":"t1","description":"Mercado","descriptionRaw":"COMPRA MERCADO 21/11","amount":-260.5,"date":"2026-11-21T02:30:00.000Z","type":"DEBIT","status":"POSTED","category":"Groceries","categoryId":"07010000"}],
             "next":"?accountId=c1&after=abc"}
            """;
        pluggy.Respostas["/v2/transactions?accountId=c1&after=abc"] = """
            {"results":[{"id":"t2","description":"Pix recebido","amount":150,"date":"2026-11-22T15:00:00.000Z","type":"CREDIT","status":"PENDING","category":"Transfers",
              "paymentData":{"paymentMethod":"PIX","payer":{"name":"12345678 JOANA PEREIRA LIMA"},"receiver":{"name":"Maria Teste"}}}],
             "next":null}
            """;

        var transacoes = await provider.ListarTransacoesAsync("c1", new DateOnly(2026, 11, 1), default);

        Assert.Equal(2, transacoes.Count);
        var mercado = transacoes[0];
        Assert.Equal(Direcao.Saida, mercado.Direcao);
        Assert.Equal(260.5m, mercado.Valor);
        Assert.Equal(new DateOnly(2026, 11, 20), mercado.Data);   // 02:30Z é 23:30 do dia 20 em Brasília
        Assert.Equal("Groceries", mercado.CategoriaAgregador);
        Assert.True(mercado.Confirmada);
        Assert.Equal(Direcao.Entrada, transacoes[1].Direcao);
        Assert.False(transacoes[1].Confirmada);
        // Na entrada, o outro lado é quem pagou
        Assert.Equal((TransferenciaEntrePessoas.Pix, "Joana Pereira Lima"), (transacoes[1].MeioDePagamento, transacoes[1].Contraparte));
        Assert.Null(mercado.MeioDePagamento);
    }

    [Fact]
    public async Task Contas_faturas_e_emprestimos_sao_convertidos()
    {
        var (provider, pluggy) = Criar();
        pluggy.Respostas["/accounts?itemId=i1&pageSize=500&page=1"] = """
            {"page":1,"totalPages":1,"results":[
              {"id":"a1","type":"BANK","subtype":"CHECKING_ACCOUNT","number":"1234","name":"Conta","balance":-480,"bankData":{"overdraftUsedLimit":480}},
              {"id":"a2","type":"CREDIT","subtype":"CREDIT_CARD","number":"4321","name":"Visa","marketingName":"Visa Gold","balance":3200,"creditData":{"creditLimit":3500,"minimumPayment":200,"balanceCloseDate":"2026-12-10T03:00:00.000Z","balanceDueDate":"2026-12-17T03:00:00.000Z"}}]}
            """;
        pluggy.Respostas["/bills?accountId=a2&pageSize=500&page=1"] = """
            {"page":1,"totalPages":1,"results":[{"id":"b1","dueDate":"2026-11-10T03:00:00.000Z","totalAmount":3100,"minimumPaymentAmount":200,
              "financeCharges":[{"id":"x","type":"LATE_PAYMENT_INTEREST","amount":400,"currencyCode":"BRL"},{"id":"y","type":"IOF","amount":16,"currencyCode":"BRL"}],"payments":[]}]}
            """;
        pluggy.Respostas["/loans?itemId=i1&pageSize=500&page=1"] = """
            {"page":1,"totalPages":1,"results":[{"id":"l1","itemId":"i1","productName":"Crediário","kind":"FINANCING","date":null,"currencyCode":"BRL",
              "interestRates":[{"taxPeriodicity":"YEARLY","preFixedRate":0.425761}],"installments":{"dueInstallments":6,"totalNumberOfInstallments":12,"paidInstallments":6},"payments":{"contractOutstandingBalance":1080},
              "contractDate":"2026-06-23T03:00:00.000Z","contractAmount":1500}]}
            """;

        var contas = await provider.ListarContasAsync("i1", default);
        Assert.Equal([TipoConta.Corrente, TipoConta.Cartao], contas.Select(c => c.Tipo));
        Assert.Equal(480m, contas[0].ChequeEspecialUsado);
        Assert.Equal("Visa Gold", contas[1].Nome);
        Assert.Equal((new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 17)), (contas[1].FechamentoFatura, contas[1].VencimentoFatura));
        Assert.Null(contas[0].FechamentoFatura);

        var fatura = Assert.Single(await provider.ListarFaturasAsync("a2", default));
        Assert.Equal(400m, fatura.EncargosDeAtraso);   // IOF não é encargo de atraso
        Assert.Equal(new DateOnly(2026, 11, 10), fatura.Vencimento);

        var emprestimo = Assert.Single(await provider.ListarEmprestimosAsync("i1", default));
        Assert.Equal(1080m, emprestimo.SaldoDevedor);
        Assert.Equal(0.03m, decimal.Round(emprestimo.TaxaMensal!.Value, 4));
        Assert.Equal(6, emprestimo.ParcelasRestantes);
        Assert.Equal((new DateOnly(2026, 6, 23), 1500m), (emprestimo.DataContratacao, emprestimo.ValorContratado));
        Assert.Equal((12, 6), (emprestimo.ParcelasTotal, emprestimo.ParcelasPagas));
    }

    [Fact]
    public async Task Caixinhas_vem_dos_investimentos_com_o_saldo_liquido()
    {
        var (provider, pluggy) = Criar();
        pluggy.Respostas["/investments?itemId=i1&pageSize=500&page=1"] = """
            {"page":1,"total":2,"totalPages":1,"results":[
              {"id":"v1","itemId":"i1","name":"Caixinha Viagem","type":"FIXED_INCOME","subtype":"CDB","status":"ACTIVE","amount":10120.5,"balance":10095.3},
              {"id":"v2","itemId":"i1","name":"Caixinha antiga","type":"FIXED_INCOME","subtype":"CDB","status":"TOTAL_WITHDRAWAL","amount":0,"balance":0}]}
            """;

        var investimentos = await provider.ListarInvestimentosAsync("i1", default);
        Assert.Equal([("Caixinha Viagem", 10095.3m, true), ("Caixinha antiga", 0m, false)], investimentos.Select(i => (i.Nome, i.Saldo, i.Ativo)));
        Assert.Equal("CDB", investimentos[0].Subtipo);
    }
}
