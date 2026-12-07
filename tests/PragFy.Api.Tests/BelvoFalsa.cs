using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PragFy.Api.Tests;

/// <summary>
/// A API da Belvo de mentira, no formato do OpenAPI oficial (snake_case, listas paginadas). Guarda os links por id e
/// responde as listagens pelo começo do caminho (sem o page_size).
/// </summary>
internal sealed class BelvoFalsa : HttpMessageHandler
{
    public sealed record Link(string Id, string ExternalId, string Status = "valid", string Institution = "ofbanco_teste_br_retail");

    public ConcurrentDictionary<string, Link> Links { get; } = new();

    /// <summary>Caminho (com a query, sem page_size) → itens da lista em JSON. Vale o prefixo mais longo.</summary>
    public ConcurrentDictionary<string, JsonArray> Listas { get; } = new();

    /// <summary>Links que a listagem por external_id devolve além dos do usuário (para testar que o PragFy confere o dono).</summary>
    public List<Link> LinksExtrasNaListagem { get; } = [];

    public ConcurrentQueue<string> Chamadas { get; } = new();
    public ConcurrentQueue<JsonNode> PedidosDeToken { get; } = new();

    public string? ProximaPaginaDeContas { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        Assert.Equal("Basic", req.Headers.Authorization?.Scheme);
        var caminho = req.RequestUri!.PathAndQuery;
        Chamadas.Enqueue($"{req.Method} {caminho}");
        var semPagina = string.Join('&', caminho.Split('&').Where(p => !p.StartsWith("page_size="))).Replace("?page_size=1000", "");

        if (req.Method == HttpMethod.Post && caminho == "/api/token/")
        {
            PedidosDeToken.Enqueue(JsonNode.Parse(await req.Content!.ReadAsStringAsync(ct))!);
            return Json("""{"access":"token-do-widget","refresh":"r"}""");
        }

        if (caminho.StartsWith("/api/links/"))
        {
            var id = caminho["/api/links/".Length..].TrimEnd('/');
            if (req.Method == HttpMethod.Delete)
                return new HttpResponseMessage(Links.TryRemove(id, out _) ? HttpStatusCode.NoContent : HttpStatusCode.NotFound);
            if (semPagina.StartsWith("/api/links/?external_id="))
            {
                var externalId = Uri.UnescapeDataString(semPagina["/api/links/?external_id=".Length..]);
                return Pagina(new JsonArray(Links.Values.Where(l => l.ExternalId == externalId).Concat(LinksExtrasNaListagem)
                    .Select(LinkJson).ToArray<JsonNode?>()));
            }
            return Links.TryGetValue(id, out var link) ? Json(LinkJson(link).ToJsonString()) : new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        if (caminho.StartsWith("/api/institutions/"))
            return Pagina(new JsonArray(JsonNode.Parse("""{"name":"ofbanco_teste_br_retail","display_name":"Banco Teste","primary_color":"#123456"}""")));

        var chave = Listas.Keys.Where(semPagina.StartsWith).OrderByDescending(k => k.Length).FirstOrDefault();
        return chave is null ? Pagina([]) : Pagina(Listas[chave]);
    }

    private static JsonNode LinkJson(Link l) => new JsonObject
    {
        ["id"] = l.Id, ["institution"] = l.Institution, ["access_mode"] = "recurrent", ["status"] = l.Status,
        ["external_id"] = l.ExternalId, ["created_at"] = "2026-11-01T10:00:00Z", ["last_accessed_at"] = "2026-11-02T10:00:00Z",
    };

    private static HttpResponseMessage Pagina(JsonArray itens) =>
        Json(new JsonObject { ["count"] = itens.Count, ["next"] = null, ["results"] = JsonNode.Parse(itens.ToJsonString()) }.ToJsonString());

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>Um link com uma conta corrente e as transações dadas (valor, INFLOW/OUTFLOW, descrição).</summary>
    public void CenarioContaCorrente(string linkId, string externalId, DateOnly dia, params (string Id, decimal Valor, string Tipo, string Descricao)[] transacoes)
    {
        Links[linkId] = new Link(linkId, externalId);
        var conta = $"conta-{linkId[..8]}";
        Listas[$"/api/accounts/?link={linkId}"] = new JsonArray(JsonNode.Parse($$"""
            {"id":"{{conta}}","link":"{{linkId}}","category":"CHECKING_ACCOUNT","name":"Conta Corrente","number":"12345-6",
             "balance":{"current":1500.50,"available":1500.50} }
            """));
        Listas[$"/api/transactions/?link={linkId}&account={conta}"] = new JsonArray(transacoes.Select(t => JsonNode.Parse($$"""
            {"id":"{{t.Id}}","account":{"id":"{{conta}}"},"value_date":"{{dia:yyyy-MM-dd}}","amount":{{t.Valor.ToString(System.Globalization.CultureInfo.InvariantCulture)}},
             "type":"{{t.Tipo}}","status":"PROCESSED","description":"{{t.Descricao}}","category":"Income & Payments","subcategory":"Salary",
             "operation_type":"PIX","merchant":null}
            """)).ToArray());
    }

    public void AcrescentarTransacao(string linkId, DateOnly dia, string id, decimal valor, string descricao)
    {
        var conta = $"conta-{linkId[..8]}";
        Listas[$"/api/transactions/?link={linkId}&account={conta}"].Add(JsonNode.Parse($$"""
            {"id":"{{id}}","account":{"id":"{{conta}}"},"value_date":"{{dia:yyyy-MM-dd}}","amount":{{valor.ToString(System.Globalization.CultureInfo.InvariantCulture)}},
             "type":"OUTFLOW","status":"PROCESSED","description":"{{descricao}}","category":"Food & Groceries","subcategory":"Groceries",
             "operation_type":"CARTAO","merchant":null}
            """));
    }
}
