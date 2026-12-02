using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using PragFy.Domain.OpenFinance;

namespace PragFy.Infrastructure.OpenFinance.Pluggy;

/// <summary>Seção "Pluggy": credenciais pessoais do Meu Pluggy (dotnet user-secrets / Key Vault).</summary>
public sealed class OpcoesPluggy
{
    public const string Secao = "Pluggy";

    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string UrlBase { get; set; } = "https://api.pluggy.ai";

    public bool Configurado => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

/// <summary>Guarda a API key da Pluggy entre requisições (vale 2 horas; renovamos antes).</summary>
public sealed class ChaveApiPluggy
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(110);

    public SemaphoreSlim Trava { get; } = new(1, 1);
    public string? Valor { get; set; }
    public DateTimeOffset ExpiraEm { get; set; }
}

/// <summary>
/// Cliente HTTP da API REST da Pluggy (https://api.pluggy.ai), escrito a partir do OpenAPI oficial.
/// Autentica com Client ID e Client Secret em POST /auth e renova a API key sozinho.
/// </summary>
public sealed class ClientePluggy(HttpClient http, IOptions<OpcoesPluggy> opcoes, ChaveApiPluggy chave, TimeProvider relogio)
{
    private sealed record AuthResposta(string ApiKey);

    public async Task<string> ObterApiKeyAsync(CancellationToken ct, bool forcarNova = false)
    {
        var agora = relogio.GetUtcNow();
        if (!forcarNova && chave.Valor is not null && chave.ExpiraEm > agora)
            return chave.Valor;

        await chave.Trava.WaitAsync(ct);
        try
        {
            if (!forcarNova && chave.Valor is not null && chave.ExpiraEm > relogio.GetUtcNow())
                return chave.Valor;

            var o = opcoes.Value;
            if (!o.Configurado)
                throw new OpenFinanceIndisponivelException(
                    "Credenciais do Meu Pluggy não configuradas. Defina Pluggy:ClientId e Pluggy:ClientSecret com dotnet user-secrets.");

            using var resposta = await http.PostAsJsonAsync("/auth", new { clientId = o.ClientId, clientSecret = o.ClientSecret }, ct);
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new OpenFinanceIndisponivelException(
                    $"A Pluggy recusou as credenciais ({(int)resposta.StatusCode}). Confira o Client ID e se o Client Secret venceu (validade de 180 dias).");
            resposta.EnsureSuccessStatusCode();

            var auth = await resposta.Content.ReadFromJsonAsync<AuthResposta>(ct)
                       ?? throw new OpenFinanceIndisponivelException("Resposta vazia da Pluggy em /auth.");
            chave.Valor = auth.ApiKey;
            chave.ExpiraEm = relogio.GetUtcNow() + ChaveApiPluggy.Validade;
            return auth.ApiKey;
        }
        finally
        {
            chave.Trava.Release();
        }
    }

    /// <summary>GET autenticado. Com <paramref name="nuloSe404"/>, 404 vira <c>default</c>.</summary>
    public async Task<T?> GetAsync<T>(string caminho, CancellationToken ct, bool nuloSe404 = false)
    {
        for (var tentativa = 0; ; tentativa++)
        {
            var apiKey = await ObterApiKeyAsync(ct, forcarNova: tentativa > 0);
            using var req = new HttpRequestMessage(HttpMethod.Get, caminho);
            req.Headers.Add("X-API-KEY", apiKey);
            using var resposta = await http.SendAsync(req, ct);

            // API key expirada antes da hora: pede outra uma vez
            if (resposta.StatusCode == HttpStatusCode.Unauthorized && tentativa == 0)
                continue;
            if (resposta.StatusCode == HttpStatusCode.NotFound && nuloSe404)
                return default;
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new OpenFinanceIndisponivelException($"A Pluggy recusou o acesso a {caminho} ({(int)resposta.StatusCode}).");

            resposta.EnsureSuccessStatusCode();
            return await resposta.Content.ReadFromJsonAsync<T>(ct);
        }
    }
}
