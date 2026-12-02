using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PragFy.Domain.Push;

namespace PragFy.Infrastructure.Push;

/// <summary>Seção "Push" da configuração.</summary>
public sealed class OpcoesPush
{
    public const string Secao = "Push";

    /// <summary>
    /// Token de acesso do Expo, só se a "segurança reforçada de push" estiver ligada no expo.dev.
    /// Sem ele, o Expo aceita os envios normalmente.
    /// </summary>
    public string? TokenAcessoExpo { get; set; }
}

/// <summary>
/// Envio pelo serviço de push do Expo (https://exp.host/--/api/v2/push/send), que entrega pelo FCM no Android.
/// Gratuito e sem chave obrigatória; até 100 mensagens por requisição.
/// </summary>
public sealed class ExpoPush(HttpClient http, IOptions<OpcoesPush> opcoes, ILogger<ExpoPush> log) : IEnvioPush
{
    public const string UrlBase = "https://exp.host";
    private const int LimitePorRequisicao = 100;

    /// <summary>Canal de notificação que o app cria no Android (sem ele, o Android não mostra a notificação).</summary>
    public const string Canal = "default";

    public async Task<IReadOnlyList<ResultadoPush>> EnviarAsync(IReadOnlyList<MensagemPush> mensagens, CancellationToken ct)
    {
        var resultados = new List<ResultadoPush>(mensagens.Count);
        foreach (var lote in mensagens.Chunk(LimitePorRequisicao))
            resultados.AddRange(await EnviarLoteAsync(lote, ct));
        return resultados;
    }

    private async Task<IEnumerable<ResultadoPush>> EnviarLoteAsync(MensagemPush[] lote, CancellationToken ct)
    {
        var corpo = lote.Select(m => new MensagemExpo(m.Token, m.Titulo, m.Texto,
            m.Link is null ? null : new Dictionary<string, string> { ["link"] = m.Link }, "default", Canal, "high"));

        using var requisicao = new HttpRequestMessage(HttpMethod.Post, "/--/api/v2/push/send") { Content = JsonContent.Create(corpo) };
        if (!string.IsNullOrWhiteSpace(opcoes.Value.TokenAcessoExpo))
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opcoes.Value.TokenAcessoExpo);

        using var resposta = await http.SendAsync(requisicao, ct);
        if (!resposta.IsSuccessStatusCode)
            throw new HttpRequestException($"Expo Push respondeu {(int)resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync(ct)}");

        var tickets = (await resposta.Content.ReadFromJsonAsync<RespostaExpo>(ct))?.Data ?? [];
        if (tickets.Count != lote.Length)
            throw new HttpRequestException($"Expo Push devolveu {tickets.Count} resultados para {lote.Length} mensagens.");

        return tickets.Select(t =>
        {
            if (t.Status == "ok") return ResultadoPush.Enviado;
            log.LogWarning("Push recusado pelo Expo: {Erro} {Mensagem}", t.Details?.Error, t.Message);
            return t.Details?.Error == "DeviceNotRegistered" ? ResultadoPush.TokenInvalido : ResultadoPush.Falhou;
        }).ToList();
    }

    private sealed record MensagemExpo(
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("body")] string Body,
        [property: JsonPropertyName("data"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, string>? Data,
        [property: JsonPropertyName("sound")] string Sound,
        [property: JsonPropertyName("channelId")] string ChannelId,
        [property: JsonPropertyName("priority")] string Priority);

    private sealed record RespostaExpo([property: JsonPropertyName("data")] List<TicketExpo>? Data);

    private sealed record TicketExpo(
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("details")] DetalhesExpo? Details);

    private sealed record DetalhesExpo([property: JsonPropertyName("error")] string? Error);
}
