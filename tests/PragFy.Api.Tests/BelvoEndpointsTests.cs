using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Api.Edicoes;
using PragFy.Api.OpenFinance;
using PragFy.Domain.Edicoes;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Identidade;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

/// <summary>Edição Comercial: conexão pelo widget da Belvo, webhooks e remoção (docs/decisoes.md #10a).</summary>
public class BelvoEndpointsTests(PragFyApiFactoryComercial factory) : IClassFixture<PragFyApiFactoryComercial>
{
    // CPF fictício, válido só na conta dos dígitos
    private const string CpfDeTeste = "529.982.247-25";
    private const string Retorno = "pragfy-comercial://conexao-belvo";
    private static readonly DateOnly Dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);

    private async Task<(HttpClient Client, string UsuarioId)> UsuarioAsync(string email)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        var eu = await client.GetFromJsonAsync<JsonObject>("/api/eu");
        return (client, eu!["id"]!.GetValue<string>());
    }

    private async Task<HttpResponseMessage> WebhookAsync(string codigo, string linkId, string? externalId, string? token = PragFyApiFactoryComercial.TokenWebhook)
    {
        var client = factory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/belvo")
        {
            Content = JsonContent.Create(new Dictionary<string, string?>
            {
                ["webhook_id"] = Guid.NewGuid().ToString(), ["webhook_type"] = "TRANSACTIONS", ["webhook_code"] = codigo,
                ["link_id"] = linkId, ["request_id"] = "r", ["external_id"] = externalId,
            }),
        };
        if (token is not null) req.Headers.TryAddWithoutValidation("Authorization", token);
        return await client.SendAsync(req);
    }

    private async Task<List<ConexaoResposta>> ConexoesAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!;

    [Fact]
    public async Task Config_da_Comercial_traz_o_widget_e_o_portal_de_consentimentos()
    {
        var config = (await factory.CreateClient().GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes))!;

        Assert.Equal(Edicao.Comercial, config.Edicao);
        Assert.True(config.Funcionalidades.ConexaoPorWidget);
        Assert.True(config.OpenFinanceConfigurado);   // o provider da Belvo, com as chaves
        Assert.StartsWith("https://", config.UrlPortalConsentimentos);
    }

    [Fact]
    public async Task Widget_confere_o_cpf_e_o_retorno_e_manda_o_usuario_como_external_id()
    {
        var (client, usuarioId) = await UsuarioAsync("widget@pragfy.test");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/conexoes/widget", new { cpf = "123.456.789-00", nome = "Maria", retorno = Retorno })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/conexoes/widget", new { cpf = CpfDeTeste, nome = "Maria", retorno = "https://outro.site/roubo" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/conexoes/widget", new { cpf = CpfDeTeste, retorno = Retorno })).StatusCode);   // sem nome

        var r = await client.PostAsJsonAsync("/api/conexoes/widget", new { cpf = CpfDeTeste, nome = "Maria Teste", retorno = Retorno });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var url = (await r.Content.ReadFromJsonAsync<WidgetResposta>())!.Url;
        Assert.StartsWith("https://widget.belvo.io/?access_token=token-do-widget", url);
        Assert.Contains($"external_id={usuarioId}", url);
        Assert.Contains("country_codes=BR", url);

        var pedido = factory.Belvo.PedidosDeToken.Last();
        Assert.Equal("52998224725", pedido["widget"]!["consent"]!["identification_info"]![0]!["number"]!.GetValue<string>());
        Assert.StartsWith("https://api.pragfy.test/api/conexoes/belvo/retorno?retorno=pragfy-comercial",
            pedido["widget"]!["callback_urls"]!["success"]!.GetValue<string>());

        // O CPF não fica em lugar nenhum do PragFy
        using var escopo = factory.Services.CreateScope();
        var usuario = await escopo.ServiceProvider.GetRequiredService<PragFyDbContext>().Users.SingleAsync(u => u.Id == usuarioId);
        Assert.DoesNotContain("52998224725", System.Text.Json.JsonSerializer.Serialize(usuario));
    }

    [Fact]
    public async Task Concluir_cadastra_so_os_links_do_usuario_e_ja_traz_os_dados()
    {
        var (client, usuarioId) = await UsuarioAsync("concluir@pragfy.test");
        var linkId = Guid.NewGuid().ToString();
        factory.Belvo.CenarioContaCorrente(linkId, usuarioId, Dia, ($"{linkId[..8]}-t1", 3200m, "INFLOW", "Salario empresa ficticia"));
        // A listagem devolve também um link de outra pessoa: o PragFy confere o external_id
        var alheio = new BelvoFalsa.Link(Guid.NewGuid().ToString(), Guid.NewGuid().ToString());
        factory.Belvo.LinksExtrasNaListagem.Add(alheio);
        try
        {
            var r = await client.PostAsync("/api/conexoes/belvo/concluir", null);

            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            var nova = Assert.Single((await r.Content.ReadFromJsonAsync<ConcluirConexaoResposta>(JsonTeste.Opcoes))!.Novas);
            Assert.Equal(linkId, nova.ItemId);
            Assert.Equal("Banco Teste", nova.Banco);
            Assert.Equal(1, nova.Contas);
            Assert.NotNull(nova.SincronizadoEm);

            // De novo: nada a cadastrar
            var outra = await client.PostAsync("/api/conexoes/belvo/concluir", null);
            Assert.Empty((await outra.Content.ReadFromJsonAsync<ConcluirConexaoResposta>(JsonTeste.Opcoes))!.Novas);
            Assert.DoesNotContain(await ConexoesAsync(client), c => c.ItemId == alheio.Id);
        }
        finally
        {
            factory.Belvo.LinksExtrasNaListagem.Clear();
        }
    }

    [Fact]
    public async Task Webhook_sem_o_token_e_recusado()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await WebhookAsync("historical_update", Guid.NewGuid().ToString(), null, token: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WebhookAsync("historical_update", Guid.NewGuid().ToString(), null, token: "errado")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync("historical_update", Guid.NewGuid().ToString(), null, token: $"Bearer {PragFyApiFactoryComercial.TokenWebhook}")).StatusCode);
    }

    [Fact]
    public async Task Webhook_de_dados_novos_sincroniza_e_o_de_consentimento_vencido_avisa()
    {
        var (client, usuarioId) = await UsuarioAsync("webhook@pragfy.test");
        var linkId = Guid.NewGuid().ToString();
        factory.Belvo.CenarioContaCorrente(linkId, usuarioId, Dia, ($"{linkId[..8]}-t1", 3200m, "INFLOW", "Salario empresa ficticia"));
        await client.PostAsync("/api/conexoes/belvo/concluir", null);

        factory.Belvo.AcrescentarTransacao(linkId, Dia, $"{linkId[..8]}-t2", 85.40m, "Mercado ficticio");
        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync("new_transactions_available", linkId, usuarioId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync("new_transactions_available", linkId, usuarioId)).StatusCode);   // repetido: nada duplica

        var extrato = await client.GetFromJsonAsync<JsonObject>($"/api/transacoes?mes={Dia:yyyy-MM}");
        Assert.Equal(2, extrato!["transacoes"]!.AsArray().Count);

        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync("openfinance_consent_expired", linkId, usuarioId)).StatusCode);

        var conexao = Assert.Single(await ConexoesAsync(client));
        Assert.Contains("consentimento venceu", conexao.Erro);
        using var escopo = factory.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
        Assert.True(await db.Notificacoes.IgnoreQueryFilters().AnyAsync(n => n.UsuarioId == usuarioId && n.Tipo == Notificacao.TipoErroConexao));
    }

    [Fact]
    public async Task Webhook_de_link_que_o_app_nao_concluiu_cadastra_pelo_dono_na_Belvo()
    {
        var (client, usuarioId) = await UsuarioAsync("sem-volta@pragfy.test");
        var linkId = Guid.NewGuid().ToString();
        factory.Belvo.CenarioContaCorrente(linkId, usuarioId, Dia, ($"{linkId[..8]}-t1", 50m, "OUTFLOW", "Padaria ficticia"));

        // external_id no corpo diz uma coisa, a Belvo diz outra: vale a Belvo
        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync("historical_update", linkId, Guid.NewGuid().ToString())).StatusCode);

        var conexao = Assert.Single(await ConexoesAsync(client));
        Assert.Equal(linkId, conexao.ItemId);
        Assert.Equal(1, conexao.Contas);
    }

    [Fact]
    public async Task Remover_a_conexao_apaga_o_link_na_Belvo()
    {
        var (client, usuarioId) = await UsuarioAsync("remover@pragfy.test");
        var linkId = Guid.NewGuid().ToString();
        factory.Belvo.CenarioContaCorrente(linkId, usuarioId, Dia);
        await client.PostAsync("/api/conexoes/belvo/concluir", null);
        var conexao = Assert.Single(await ConexoesAsync(client));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/conexoes/{conexao.Id}")).StatusCode);

        Assert.Contains($"DELETE /api/links/{linkId}/", factory.Belvo.Chamadas);
        Assert.False(factory.Belvo.Links.ContainsKey(linkId));
        Assert.Empty(await ConexoesAsync(client));
    }

    [Fact]
    public async Task Apagar_a_conta_revoga_os_consentimentos_na_Belvo()
    {
        var (client, usuarioId) = await UsuarioAsync("apagar-belvo@pragfy.test");
        var linkId = Guid.NewGuid().ToString();
        factory.Belvo.CenarioContaCorrente(linkId, usuarioId, Dia);
        await client.PostAsync("/api/conexoes/belvo/concluir", null);

        var r = await client.PostAsJsonAsync("/api/eu/apagar", new { senha = ApiCliente.Senha });

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.False(factory.Belvo.Links.ContainsKey(linkId));
    }

    [Theory]
    [InlineData("pragfy-comercial://conexao-belvo", "pragfy-comercial://conexao-belvo?resultado=sucesso")]
    [InlineData("exp://192.168.0.10:8081/--/conexao-belvo", "exp://192.168.0.10:8081/--/conexao-belvo?resultado=sucesso")]
    [InlineData("https://outro.site/roubo", null)]
    [InlineData("javascript:alert(1)", null)]
    public async Task Retorno_do_widget_so_volta_para_o_app(string retorno, string? destino)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var r = await client.GetAsync($"/api/conexoes/belvo/retorno?retorno={Uri.EscapeDataString(retorno)}&resultado=sucesso");

        if (destino is null)
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.Equal(destino, r.Headers.Location!.OriginalString);
        }
    }
}

/// <summary>Na Pessoal, nada da Belvo: o widget é recusado e o portal não aparece.</summary>
public class BelvoNaPessoalTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    [Fact]
    public async Task Widget_e_portal_ficam_de_fora()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "pessoal-widget@pragfy.test");

        var r = await client.PostAsJsonAsync("/api/conexoes/widget", new { cpf = "529.982.247-25", nome = "Maria", retorno = "pragfy://conexao-belvo" });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);

        var config = (await client.GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes))!;
        Assert.Equal(Edicao.Pessoal, config.Edicao);
        Assert.Null(config.UrlPortalConsentimentos);

        // Sem token de webhook configurado, nenhum aviso entra
        var webhook = await factory.CreateClient().PostAsJsonAsync("/api/webhooks/belvo", new { webhook_code = "historical_update", link_id = "x" });
        Assert.Equal(HttpStatusCode.Unauthorized, webhook.StatusCode);
    }
}
