using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using PragFy.Domain.OpenFinance;

namespace PragFy.Infrastructure.OpenFinance.Pluggy;

/// <summary>
/// Seção "Pluggy": as credenciais do Meu Pluggy do dono do servidor (dotnet user-secrets / .env).
/// Valem só para a conta do dono enquanto ela não cadastra as próprias no app; as outras contas usam as delas.
/// </summary>
public sealed class OpcoesPluggy
{
    public const string Secao = "Pluggy";

    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string UrlBase { get; set; } = "https://api.pluggy.ai";

    public bool Configurado => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    public CredenciaisPluggy? Credenciais => Configurado ? new(ClientId!.Trim(), ClientSecret!.Trim()) : null;
}

/// <summary>Client ID e Client Secret de uma aplicação no dashboard.pluggy.ai.</summary>
public sealed record CredenciaisPluggy(string ClientId, string ClientSecret)
{
    // Nunca imprimir o secret em log
    public override string ToString() => $"CredenciaisPluggy {{ ClientId = {ClientId} }}";
}

/// <summary>Guarda a API key da Pluggy de cada credencial entre requisições (vale 2 horas; renovamos antes).</summary>
public sealed class ChavesApiPluggy
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(110);

    internal sealed class Entrada
    {
        public SemaphoreSlim Trava { get; } = new(1, 1);
        public string? Valor { get; set; }
        public DateTimeOffset ExpiraEm { get; set; }
    }

    private readonly ConcurrentDictionary<string, Entrada> _porCredencial = new();

    /// <summary>Pela credencial inteira: trocar o secret pede uma API key nova.</summary>
    internal Entrada Para(CredenciaisPluggy c) =>
        _porCredencial.GetOrAdd(c.ClientId + ":" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(c.ClientSecret))), _ => new());
}

/// <summary>
/// Cliente HTTP da API REST da Pluggy (https://api.pluggy.ai), escrito a partir do OpenAPI oficial.
/// Autentica com Client ID e Client Secret em POST /auth e renova a API key sozinho. Cada chamada diz com que credencial.
/// </summary>
public sealed class ClientePluggy(HttpClient http, ChavesApiPluggy chaves, TimeProvider relogio)
{
    private sealed record AuthResposta(string ApiKey);

    /// <summary>A Pluggy aceita a credencial? Falso quando ela recusa (401/403); outros erros viram exceção.</summary>
    public async Task<bool> CredenciaisValidasAsync(CredenciaisPluggy c, CancellationToken ct)
    {
        try
        {
            await ObterApiKeyAsync(c, ct, forcarNova: true);
            return true;
        }
        catch (CredenciaisRecusadasException)
        {
            return false;
        }
    }

    public async Task<string> ObterApiKeyAsync(CredenciaisPluggy c, CancellationToken ct, bool forcarNova = false)
    {
        var chave = chaves.Para(c);
        if (!forcarNova && chave.Valor is not null && chave.ExpiraEm > relogio.GetUtcNow())
            return chave.Valor;

        await chave.Trava.WaitAsync(ct);
        try
        {
            if (!forcarNova && chave.Valor is not null && chave.ExpiraEm > relogio.GetUtcNow())
                return chave.Valor;

            using var resposta = await http.PostAsJsonAsync("/auth", new { clientId = c.ClientId, clientSecret = c.ClientSecret }, ct);
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest)
                throw new CredenciaisRecusadasException(
                    $"A Pluggy recusou as credenciais do Meu Pluggy ({(int)resposta.StatusCode}). Confira o Client ID e se o Client Secret venceu (validade de 180 dias).");
            resposta.EnsureSuccessStatusCode();

            var auth = await resposta.Content.ReadFromJsonAsync<AuthResposta>(ct)
                       ?? throw new OpenFinanceIndisponivelException("Resposta vazia da Pluggy em /auth.");
            chave.Valor = auth.ApiKey;
            chave.ExpiraEm = relogio.GetUtcNow() + ChavesApiPluggy.Validade;
            return auth.ApiKey;
        }
        finally
        {
            chave.Trava.Release();
        }
    }

    private sealed record ConnectTokenResposta(string AccessToken);

    /// <summary>
    /// Token de 30 minutos para abrir o widget Pluggy Connect com esta credencial (POST /connect_token).
    /// <paramref name="clientUserId"/> identifica a conta do PragFy nos items que o widget criar.
    /// </summary>
    public async Task<string> CriarConnectTokenAsync(CredenciaisPluggy c, string clientUserId, CancellationToken ct)
    {
        for (var tentativa = 0; ; tentativa++)
        {
            var apiKey = await ObterApiKeyAsync(c, ct, forcarNova: tentativa > 0);
            using var req = new HttpRequestMessage(HttpMethod.Post, "/connect_token")
            {
                Content = JsonContent.Create(new { options = new { clientUserId } }),
            };
            req.Headers.Add("X-API-KEY", apiKey);
            using var resposta = await http.SendAsync(req, ct);

            if (resposta.StatusCode == HttpStatusCode.Unauthorized && tentativa == 0)
                continue;
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new OpenFinanceIndisponivelException($"A Pluggy recusou criar o token de conexão ({(int)resposta.StatusCode}).");

            resposta.EnsureSuccessStatusCode();
            var token = await resposta.Content.ReadFromJsonAsync<ConnectTokenResposta>(ct);
            return string.IsNullOrEmpty(token?.AccessToken)
                ? throw new OpenFinanceIndisponivelException("Resposta vazia da Pluggy em /connect_token.")
                : token.AccessToken;
        }
    }

    /// <summary>GET autenticado. Com <paramref name="nuloSe404"/>, 404 vira <c>default</c>.</summary>
    public async Task<T?> GetAsync<T>(CredenciaisPluggy c, string caminho, CancellationToken ct, bool nuloSe404 = false)
    {
        for (var tentativa = 0; ; tentativa++)
        {
            var apiKey = await ObterApiKeyAsync(c, ct, forcarNova: tentativa > 0);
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

/// <summary>A Pluggy recusou o Client ID e o Client Secret.</summary>
public sealed class CredenciaisRecusadasException(string mensagem) : OpenFinanceIndisponivelException(mensagem);
