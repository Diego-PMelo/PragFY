using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PragFy.Domain.OpenFinance;

namespace PragFy.Infrastructure.OpenFinance.Belvo;

/// <summary>Seção "Belvo": as chaves da conta do PragFy na Belvo (secrets do Container Apps na Comercial, user-secrets no desenvolvimento).</summary>
public sealed class OpcoesBelvo
{
    public const string Secao = "Belvo";

    public string? SecretId { get; set; }
    public string? SecretPassword { get; set; }

    /// <summary>https://sandbox.belvo.com nos testes; https://api.belvo.com em produção.</summary>
    public string UrlBase { get; set; } = "https://sandbox.belvo.com";

    public string UrlWidget { get; set; } = "https://widget.belvo.io";

    /// <summary>Portal onde o usuário vê e revoga os consentimentos (a regulação exige o link no app).</summary>
    public string UrlPortalConsentimentos { get; set; } = "https://meuportal.belvo.com/?mode=landing";

    /// <summary>Token que a Belvo manda nos webhooks (cadastrado junto com a URL do webhook). Sem ele, os webhooks são recusados.</summary>
    public string? TokenWebhook { get; set; }

    /// <summary>Endereço público da API, para os retornos do widget. Vazio: o endereço da própria requisição.</summary>
    public string? UrlPublica { get; set; }

    /// <summary>Nome da empresa e links que o widget mostra ao usuário (obrigatórios no token do Open Finance).</summary>
    public string NomeDaEmpresa { get; set; } = "PragFy";
    public string? UrlTermos { get; set; }
    public string? UrlIcone { get; set; }
    public string? UrlLogo { get; set; }

    public bool Configurado => !string.IsNullOrWhiteSpace(SecretId) && !string.IsNullOrWhiteSpace(SecretPassword);
}

/// <summary>O que vai no token do widget: quem é o usuário e para onde o widget volta.</summary>
public sealed record PedidoWidget(string ExternalId, string Cpf, string Nome, string UrlSucesso, string UrlSaida, string UrlEvento);

/// <summary>
/// Cliente HTTP da API da Belvo, escrito a partir do OpenAPI oficial. Autentica com Basic (secret id e password)
/// em toda chamada. A sincronização só faz GET: lê o que a Belvo já guardou, sem gastar o limite de consultas do Open Finance.
/// </summary>
public sealed class ClienteBelvo(HttpClient http, Microsoft.Extensions.Options.IOptions<OpcoesBelvo> opcoes)
{
    public const int TamanhoPagina = 1000;

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private OpcoesBelvo Opcoes => opcoes.Value;

    public async Task<T?> GetAsync<T>(string caminho, CancellationToken ct, bool nuloSe404 = false)
    {
        using var req = Requisicao(HttpMethod.Get, caminho);
        using var resposta = await http.SendAsync(req, ct);
        if (resposta.StatusCode == HttpStatusCode.NotFound && nuloSe404)
            return default;
        await GarantirSucessoAsync(resposta, caminho, ct);
        return await resposta.Content.ReadFromJsonAsync<T>(Json, ct);
    }

    /// <summary>Todas as páginas de uma listagem, seguindo o <c>next</c> (só dentro do endereço da Belvo).</summary>
    public async Task<List<T>> ListarAsync<T>(string caminho, CancellationToken ct)
    {
        var todos = new List<T>();
        var separador = caminho.Contains('?') ? '&' : '?';
        string? proxima = $"{caminho}{separador}page_size={TamanhoPagina}";
        for (var paginas = 0; proxima is not null && paginas < 100; paginas++)
        {
            var pagina = await GetAsync<BelvoPagina<T>>(proxima, ct);
            todos.AddRange(pagina?.Results ?? []);
            proxima = MesmoEndereco(pagina?.Next);
        }
        return todos;
    }

    /// <summary>Cria o token de acesso do widget do Open Finance para um usuário.</summary>
    public async Task<string> CriarTokenDoWidgetAsync(PedidoWidget pedido, CancellationToken ct)
    {
        var corpo = new
        {
            id = Opcoes.SecretId,
            password = Opcoes.SecretPassword,
            scopes = "read_institutions,write_links,read_links,read_consents,write_consents,write_consent_callback,delete_consents",
            fetch_resources = new[] { "ACCOUNTS", "TRANSACTIONS", "OWNERS", "BILLS", "INVESTMENTS" },
            widget = new
            {
                purpose = "Organizar suas finanças: saldo, gastos por categoria, faturas, dívidas e investimentos.",
                openfinance_feature = "consent_link_creation",
                callback_urls = new { success = pedido.UrlSucesso, exit = pedido.UrlSaida, @event = pedido.UrlEvento },
                consent = new
                {
                    terms_and_conditions_url = Opcoes.UrlTermos ?? Opcoes.UrlPortalConsentimentos,
                    permissions = new[] { "REGISTER", "ACCOUNTS", "CREDIT_CARDS", "CREDIT_OPERATIONS" },
                    identification_info = new[] { new { type = "CPF", number = pedido.Cpf, name = pedido.Nome } },
                },
                branding = new
                {
                    company_name = Opcoes.NomeDaEmpresa,
                    company_icon = Opcoes.UrlIcone,
                    company_logo = Opcoes.UrlLogo,
                    company_terms_url = Opcoes.UrlTermos ?? Opcoes.UrlPortalConsentimentos,
                },
            },
        };

        using var req = Requisicao(HttpMethod.Post, "/api/token/");
        req.Content = JsonContent.Create(corpo);
        using var resposta = await http.SendAsync(req, ct);
        await GarantirSucessoAsync(resposta, "/api/token/", ct);
        var token = await resposta.Content.ReadFromJsonAsync<RespostaToken>(Json, ct);
        return token?.Access ?? throw new OpenFinanceIndisponivelException("A Belvo não devolveu o token do widget.");
    }

    /// <summary>
    /// URL do widget hospedado para o token, no modo recorrente (a Belvo atualiza os dados sozinha). Só lista instituições
    /// do Brasil, de pessoa física e jurídica: sem o <c>country_codes</c>, a busca mistura bancos de outros países.
    /// </summary>
    public string UrlDoWidget(string token, string externalId) =>
        $"{Opcoes.UrlWidget.TrimEnd('/')}/?access_token={Uri.EscapeDataString(token)}&locale=pt&access_mode=recurrent" +
        $"&country_codes=BR&institution_types=retail,business&external_id={Uri.EscapeDataString(externalId)}";

    /// <summary>Apaga o link na Belvo, o que revoga o consentimento. Link que já não existe conta como apagado.</summary>
    public async Task ApagarLinkAsync(string linkId, CancellationToken ct)
    {
        using var req = Requisicao(HttpMethod.Delete, $"/api/links/{Uri.EscapeDataString(linkId)}/");
        req.Headers.Add("X-Belvo-Request-Mode", "async");
        using var resposta = await http.SendAsync(req, ct);
        if (resposta.StatusCode == HttpStatusCode.NotFound) return;
        await GarantirSucessoAsync(resposta, "/api/links/", ct);
    }

    private sealed record RespostaToken(string? Access, string? Refresh);

    private HttpRequestMessage Requisicao(HttpMethod metodo, string caminho)
    {
        if (!Opcoes.Configurado)
            throw new OpenFinanceIndisponivelException("O servidor não tem as chaves da Belvo (Belvo:SecretId e Belvo:SecretPassword).");
        var req = new HttpRequestMessage(metodo, caminho);
        var basico = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Opcoes.SecretId}:{Opcoes.SecretPassword}"));
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basico);
        return req;
    }

    /// <summary>O <c>next</c> da Belvo é uma URL completa: só é seguido se for do mesmo endereço configurado.</summary>
    private string? MesmoEndereco(string? next)
    {
        if (string.IsNullOrEmpty(next) || !Uri.TryCreate(next, UriKind.Absolute, out var uri)) return null;
        var base_ = http.BaseAddress ?? new Uri(Opcoes.UrlBase);
        return uri.Scheme == base_.Scheme && uri.Host == base_.Host && uri.Port == base_.Port ? uri.PathAndQuery : null;
    }

    private static async Task GarantirSucessoAsync(HttpResponseMessage resposta, string caminho, CancellationToken ct)
    {
        if (resposta.IsSuccessStatusCode) return;
        // A mensagem da Belvo explica o erro (sem dados do usuário); vai para o log e para o aviso da conexão
        var detalhe = await resposta.Content.ReadAsStringAsync(ct);
        if (detalhe.Length > 300) detalhe = detalhe[..300];
        var texto = $"A Belvo respondeu {(int)resposta.StatusCode} em {caminho}: {detalhe}";
        if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new OpenFinanceIndisponivelException(texto);
        throw new HttpRequestException(texto, null, resposta.StatusCode);
    }
}
