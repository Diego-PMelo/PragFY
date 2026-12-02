using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PragFy.Domain.Push;
using PragFy.Infrastructure.Push;

namespace PragFy.Api.Tests;

/// <summary>O cliente do Expo Push contra respostas no formato da documentação (sem rede).</summary>
public class ExpoPushTests
{
    private sealed class ServidorFalso(HttpStatusCode status, string resposta) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Requisicao, string Corpo)> Recebidas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Recebidas.Add((request, await request.Content!.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(status) { Content = new StringContent(resposta, Encoding.UTF8, "application/json") };
        }
    }

    private static ExpoPush Cliente(ServidorFalso servidor, string? tokenAcesso = null) =>
        new(new HttpClient(servidor) { BaseAddress = new Uri(ExpoPush.UrlBase) },
            Options.Create(new OpcoesPush { TokenAcessoExpo = tokenAcesso }), NullLogger<ExpoPush>.Instance);

    [Fact]
    public async Task Envia_no_formato_do_expo_e_entende_cada_resultado()
    {
        var servidor = new ServidorFalso(HttpStatusCode.OK, """
            { "data": [
              { "status": "ok", "id": "a" },
              { "status": "error", "message": "not registered", "details": { "error": "DeviceNotRegistered" } },
              { "status": "error", "message": "too big", "details": { "error": "MessageTooBig" } }
            ] }
            """);
        var mensagens = new[]
        {
            new MensagemPush("ExponentPushToken[a]", "3 para classificar", "Toque para ver.", "/classificar"),
            new MensagemPush("ExponentPushToken[b]", "Título", "Texto", null),
            new MensagemPush("ExponentPushToken[c]", "Título", "Texto", null),
        };

        var resultados = await Cliente(servidor, tokenAcesso: "segredo").EnviarAsync(mensagens, CancellationToken.None);

        Assert.Equal([ResultadoPush.Enviado, ResultadoPush.TokenInvalido, ResultadoPush.Falhou], resultados);
        var (requisicao, corpo) = Assert.Single(servidor.Recebidas);
        Assert.Equal("https://exp.host/--/api/v2/push/send", requisicao.RequestUri!.ToString());
        Assert.Equal("Bearer segredo", requisicao.Headers.Authorization!.ToString());

        var primeira = JsonDocument.Parse(corpo).RootElement[0];
        Assert.Equal("ExponentPushToken[a]", primeira.GetProperty("to").GetString());
        Assert.Equal("3 para classificar", primeira.GetProperty("title").GetString());
        Assert.Equal("/classificar", primeira.GetProperty("data").GetProperty("link").GetString());
        Assert.Equal("default", primeira.GetProperty("channelId").GetString());
        Assert.False(JsonDocument.Parse(corpo).RootElement[1].TryGetProperty("data", out _));
    }

    [Fact]
    public async Task Divide_em_lotes_de_100()
    {
        var servidor = new ServidorFalso(HttpStatusCode.OK, "{ \"data\": [" + string.Join(",", Enumerable.Repeat("{\"status\":\"ok\"}", 100)) + "] }");
        var mensagens = Enumerable.Range(0, 100).Select(i => new MensagemPush($"ExponentPushToken[{i}]", "t", "x", null)).ToList();

        await Cliente(servidor).EnviarAsync(mensagens, CancellationToken.None);

        Assert.Null(Assert.Single(servidor.Recebidas).Requisicao.Headers.Authorization);
    }

    [Fact]
    public async Task Erro_da_requisicao_inteira_lanca_para_tentar_de_novo()
    {
        var servidor = new ServidorFalso(HttpStatusCode.TooManyRequests, """{ "errors": [ { "code": "TOO_MANY_REQUESTS" } ] }""");
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Cliente(servidor).EnviarAsync([new MensagemPush("ExponentPushToken[a]", "t", "x", null)], CancellationToken.None));
    }
}
