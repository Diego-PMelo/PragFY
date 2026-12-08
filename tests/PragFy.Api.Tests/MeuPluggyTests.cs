using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PragFy.Api.Identidade;
using PragFy.Api.OpenFinance;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Identidade;
using PragFy.Infrastructure.OpenFinance.Pluggy;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

/// <summary>
/// Cada conta com o próprio Meu Pluggy (docs/decisoes.md #4): o cliente da Pluggy de verdade, contra uma Pluggy gravada
/// que só mostra cada item para a credencial que o criou. Classe própria para ter um banco só dela (o dono é a primeira conta).
/// </summary>
public class MeuPluggyTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    /// <summary>Duas contas do Meu Pluggy, cada uma com os próprios items (nomes de mentira).</summary>
    private sealed class DuasContasNaPluggy : HttpMessageHandler
    {
        public static readonly Dictionary<string, string> Secrets = new()
        {
            ["id-do-servidor"] = "secret-do-servidor",
            ["id-da-ana"] = "secret-da-ana",
            ["id-do-bruno"] = "secret-do-bruno",
        };

        /// <summary>itemId → Client ID dono do item.</summary>
        public Dictionary<string, string> Itens { get; } = [];

        /// <summary>Cada chamada: o Client ID da API key usada e o caminho.</summary>
        public ConcurrentQueue<(string ClientId, string Caminho)> Chamadas { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            var caminho = req.RequestUri!.PathAndQuery;
            if (caminho == "/auth")
            {
                var corpo = JsonDocument.Parse(await req.Content!.ReadAsStringAsync(ct)).RootElement;
                var id = corpo.GetProperty("clientId").GetString()!;
                return Secrets.TryGetValue(id, out var secret) && secret == corpo.GetProperty("clientSecret").GetString()
                    ? Json($$"""{"apiKey":"chave:{{id}}"}""")
                    : new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            var clientId = req.Headers.GetValues("X-API-KEY").Single()["chave:".Length..];
            Chamadas.Enqueue((clientId, caminho));
            if (caminho == "/connect_token")
            {
                var usuario = JsonDocument.Parse(await req.Content!.ReadAsStringAsync(ct)).RootElement
                    .GetProperty("options").GetProperty("clientUserId").GetString();
                return Json($$"""{"accessToken":"token:{{clientId}}:{{usuario}}"}""");
            }
            if (caminho.StartsWith("/items/", StringComparison.Ordinal))
            {
                var itemId = caminho["/items/".Length..];
                return Itens.TryGetValue(itemId, out var dono) && dono == clientId
                    ? Json($$$"""{"id":"{{{itemId}}}","status":"UPDATED","executionStatus":"SUCCESS","connector":{"name":"Banco Exemplo","primaryColor":"3355FF"}}""")
                    : new HttpResponseMessage(HttpStatusCode.NotFound);
            }
            // Contas, investimentos e empréstimos: nenhum (o teste olha só com que credencial cada item é lido)
            return Json("""{"page":1,"totalPages":1,"results":[]}""");
        }

        private static HttpResponseMessage Json(string json) =>
            new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    private readonly DuasContasNaPluggy _pluggy = new();

    /// <summary>A API com o Meu Pluggy de verdade (no lugar do falso) e as credenciais do dono no servidor.</summary>
    private WebApplicationFactory<Program> Api() => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("Pluggy:ClientId", "id-do-servidor");
        b.UseSetting("Pluggy:ClientSecret", "secret-do-servidor");
        b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IOpenFinanceProvider>();
            s.AddScoped<IOpenFinanceProvider, MeuPluggyProvider>();
            s.AddHttpClient<ClientePluggy>().ConfigurePrimaryHttpMessageHandler(() => _pluggy);
        });
    });

    private static async Task<(HttpClient Client, string Id)> ContaAsync(WebApplicationFactory<Program> api, string email, DateTimeOffset criadaEm)
    {
        string id;
        using (var scope = api.Services.CreateScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            // O dono é o mesmo nos dois testes (a ordem entre eles não importa)
            var u = await usuarios.FindByEmailAsync(email);
            if (u is null)
            {
                u = new Usuario { UserName = email, Email = email, CriadoEm = criadaEm };
                Assert.True((await usuarios.CreateAsync(u, ApiCliente.Senha)).Succeeded);
            }
            id = u.Id;
        }
        var client = api.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiCliente.Senha });
        login.EnsureSuccessStatusCode();
        var token = await login.Content.ReadFromJsonAsync<TokenResposta>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return (client, id);
    }

    /// <summary>A conta mais antiga do banco desta classe: a do dono do servidor.</summary>
    private static readonly DateTimeOffset CriacaoDoDono = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static async Task<CredenciaisMeuPluggyResposta> CredenciaisAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<CredenciaisMeuPluggyResposta>("/api/eu/meu-pluggy", JsonTeste.Opcoes))!;

    [Fact]
    public async Task Cada_conta_le_so_os_bancos_do_proprio_Meu_Pluggy()
    {
        await using var api = Api();
        var agora = DateTimeOffset.UtcNow;
        var (dono, _) = await ContaAsync(api, "dono@pragfy.test", CriacaoDoDono);
        var (ana, anaId) = await ContaAsync(api, "ana@pragfy.test", agora.AddDays(-2));
        var (bruno, _) = await ContaAsync(api, "bruno@pragfy.test", agora.AddDays(-1));
        string itemDoDono = Guid.NewGuid().ToString(), itemDaAna = Guid.NewGuid().ToString(), outroItemDaAna = Guid.NewGuid().ToString(),
            itemDoBruno = Guid.NewGuid().ToString();
        _pluggy.Itens[itemDoDono] = "id-do-servidor";
        _pluggy.Itens[itemDaAna] = "id-da-ana";
        _pluggy.Itens[outroItemDaAna] = "id-da-ana";
        _pluggy.Itens[itemDoBruno] = "id-do-bruno";

        // O dono usa as credenciais do servidor; as outras contas começam sem nenhuma
        Assert.Equal(new CredenciaisMeuPluggyResposta(true, "servidor", "idor", null), await CredenciaisAsync(dono));
        Assert.False((await CredenciaisAsync(ana)).Configuradas);
        var semCredencial = await ana.PostAsJsonAsync("/api/conexoes", new { itemId = itemDaAna });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, semCredencial.StatusCode);
        Assert.Contains("credenciais do Meu Pluggy", await semCredencial.Content.ReadAsStringAsync());

        // Credencial recusada pela Pluggy não é guardada
        var recusada = await ana.PutAsJsonAsync("/api/eu/meu-pluggy", new { clientId = "id-da-ana", clientSecret = "errado" });
        Assert.Equal(HttpStatusCode.BadRequest, recusada.StatusCode);
        Assert.False((await CredenciaisAsync(ana)).Configuradas);

        Assert.Equal(HttpStatusCode.OK, (await ana.PutAsJsonAsync("/api/eu/meu-pluggy", new { clientId = "id-da-ana", clientSecret = "secret-da-ana" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bruno.PutAsJsonAsync("/api/eu/meu-pluggy", new { clientId = " id-do-bruno ", clientSecret = "secret-do-bruno" })).StatusCode);
        var daAna = await CredenciaisAsync(ana);
        Assert.Equal(("conta", "-ana"), (daAna.Origem, daAna.ClientIdFinal));

        // O secret fica criptografado no banco, ligado à conta
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            var guardado = await db.CredenciaisPluggy.IgnoreQueryFilters().SingleAsync(c => c.UsuarioId == anaId);
            Assert.DoesNotContain("secret-da-ana", guardado.SecretProtegido);
            Assert.StartsWith("v1.", guardado.SecretProtegido);
        }

        // Cada conta conecta o próprio banco
        Assert.Equal(HttpStatusCode.Created, (await dono.PostAsJsonAsync("/api/conexoes", new { itemId = itemDoDono })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ana.PostAsJsonAsync("/api/conexoes", new { itemId = itemDaAna })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await bruno.PostAsJsonAsync("/api/conexoes", new { itemId = itemDoBruno })).StatusCode);

        // Um item do Meu Pluggy da Ana, ainda não cadastrado no PragFy, não abre com a credencial do Bruno
        var alheio = await bruno.PostAsJsonAsync("/api/conexoes", new { itemId = outroItemDaAna });
        Assert.Equal(HttpStatusCode.NotFound, alheio.StatusCode);

        // A sincronização diária lê cada conexão com a credencial da conta dona
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            Assert.Equal(3, await db.Conexoes.IgnoreQueryFilters().CountAsync());
        }
        while (_pluggy.Chamadas.TryDequeue(out _)) { }
        await api.Services.GetRequiredService<SincronizacaoJob>().SincronizarTodasAsync(default);

        var chamadas = _pluggy.Chamadas.ToList();
        Assert.NotEmpty(chamadas);
        foreach (var (item, clientId) in new[] { (itemDoDono, "id-do-servidor"), (itemDaAna, "id-da-ana"), (itemDoBruno, "id-do-bruno") })
        {
            var doItem = chamadas.Where(c => c.Caminho.Contains(item, StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(doItem);
            Assert.All(doItem, c => Assert.Equal(clientId, c.ClientId));
        }
        Assert.DoesNotContain(chamadas, c => c.Caminho.Contains(outroItemDaAna, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Token_do_widget_sai_com_a_credencial_da_propria_conta()
    {
        await using var api = Api();
        var (dono, donoId) = await ContaAsync(api, "dono@pragfy.test", CriacaoDoDono);
        var (davi, daviId) = await ContaAsync(api, "davi@pragfy.test", DateTimeOffset.UtcNow);

        // Sem credencial, não há widget: a conta precisa cadastrar o Client ID e o Client Secret antes
        var semCredencial = await davi.PostAsync("/api/eu/meu-pluggy/token-conexao", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, semCredencial.StatusCode);
        Assert.Contains("credenciais do Meu Pluggy", await semCredencial.Content.ReadAsStringAsync());

        // Com a própria credencial, o token é da aplicação dela e leva o id da conta
        Assert.Equal(HttpStatusCode.OK, (await davi.PutAsJsonAsync("/api/eu/meu-pluggy", new { clientId = "id-do-bruno", clientSecret = "secret-do-bruno" })).StatusCode);
        var doDavi = await davi.PostAsync("/api/eu/meu-pluggy/token-conexao", null);
        Assert.Equal(HttpStatusCode.OK, doDavi.StatusCode);
        Assert.Equal($"token:id-do-bruno:{daviId}", (await doDavi.Content.ReadFromJsonAsync<TokenDeConexaoResposta>(JsonTeste.Opcoes))!.AccessToken);

        // O dono, sem credencial própria, usa a do servidor
        var doDono = await dono.PostAsync("/api/eu/meu-pluggy/token-conexao", null);
        Assert.Equal($"token:id-do-servidor:{donoId}", (await doDono.Content.ReadFromJsonAsync<TokenDeConexaoResposta>(JsonTeste.Opcoes))!.AccessToken);

        // A página do widget é pública (o token vai no fragmento da URL), sem cache, e só abre o conector Meu Pluggy
        var pagina = await api.CreateClient().GetAsync("/conectar-meu-pluggy");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        Assert.Equal("text/html", pagina.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", pagina.Headers.CacheControl?.ToString());
        var html = await pagina.Content.ReadAsStringAsync();
        Assert.Contains("connectorIds: [200]", html);
        Assert.Contains("pragfy|pragfy-comercial|exp|exps", html);
    }

    [Fact]
    public async Task Credencial_do_servidor_vale_so_para_o_dono_e_a_propria_tem_prioridade()
    {
        await using var api = Api();
        var (dono, _) = await ContaAsync(api, "dono@pragfy.test", CriacaoDoDono);
        var (carla, carlaId) = await ContaAsync(api, "carla@pragfy.test", DateTimeOffset.UtcNow);

        // Sem a própria, só o dono usa a do servidor
        Assert.Equal("servidor", (await CredenciaisAsync(dono)).Origem);
        Assert.False((await CredenciaisAsync(carla)).Configuradas);

        // Com a própria credencial, a conta usa a dela
        Assert.Equal(HttpStatusCode.OK, (await carla.PutAsJsonAsync("/api/eu/meu-pluggy", new { clientId = "id-da-ana", clientSecret = "secret-da-ana" })).StatusCode);
        using (var scope = api.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<UsuarioAtual>().DefinirParaTarefa(carlaId);
            var resolvidas = await scope.ServiceProvider.GetRequiredService<IFonteDeCredenciaisPluggy>().ResolverAsync(default);
            Assert.Equal(new CredenciaisPluggy("id-da-ana", "secret-da-ana"), resolvidas!.Credenciais);
            Assert.Equal(OrigemCredenciais.Conta, resolvidas.Origem);
        }

        // Campos vazios explicam o que falta
        var vazia = await carla.PutAsJsonAsync("/api/eu/meu-pluggy", new { clientId = "", clientSecret = "" });
        Assert.Equal(HttpStatusCode.BadRequest, vazia.StatusCode);
        var corpo = await vazia.Content.ReadAsStringAsync();
        Assert.Contains("clientId", corpo);
        Assert.Contains("clientSecret", corpo);
    }
}
