using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using PragFy.Domain.IA;

namespace PragFy.Infrastructure.IA;

/// <summary>Seção "Anthropic": chave da Claude API (dotnet user-secrets / Key Vault) e modelo.</summary>
public sealed class OpcoesAnthropic
{
    public const string Secao = "Anthropic";

    public string? ApiKey { get; set; }
    public string Modelo { get; set; } = "claude-opus-5-5";

    public bool Configurado => !string.IsNullOrWhiteSpace(ApiKey);
}

/// <summary>Cliente da Claude compartilhado (o SDK reaproveita as conexões).</summary>
public sealed class ClienteAnthropic(IOptions<OpcoesAnthropic> opcoes)
{
    private readonly Lazy<AnthropicClient> _cliente = new(() => new AnthropicClient { ApiKey = opcoes.Value.ApiKey });

    public AnthropicClient Obter() => opcoes.Value.Configurado
        ? _cliente.Value
        : throw new IaIndisponivelException("A IA não está configurada. Defina Anthropic:ApiKey com dotnet user-secrets.");
}

/// <summary>
/// Tarefas de IA do PragFy na Claude API (SDK oficial). Cada chamada usa o prompt de sistema fixo em cache,
/// saída estruturada quando o resultado vai para a tela, effort ajustado por tarefa e,
/// em caso de recusa, a reserva automática da própria API (fallbacks).
/// </summary>
public sealed class AssistenteClaude(ClienteAnthropic cliente, IOptions<OpcoesAnthropic> opcoes) : IAssistenteIA
{
    private const string BetaFallback = "server-side-fallback-2026-07-01";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed record ListaEconomias(List<EconomiaProposta> Sugestoes);
    private sealed record SugestaoCategoriaBruta(string TransacaoId, string CategoriaId, string Porque);
    private sealed record ListaCategorias(List<SugestaoCategoriaBruta> Sugestoes);

    public bool Configurado => opcoes.Value.Configurado;

    public async Task<RespostaIA<LeituraDiagnostico>> LerDiagnosticoAsync(string contexto, CancellationToken ct)
    {
        var (json, uso) = await GerarAsync($"{Prompts.Leitura}\n\n{contexto}", Effort.High, Prompts.SchemaLeitura, ct);
        return new(Ler<LeituraDiagnostico>(json), uso);
    }

    public async Task<RespostaIA<IReadOnlyList<EconomiaProposta>>> SugerirEconomiasAsync(
        string contexto, IReadOnlyList<GastoDaCategoria> gastos, CancellationToken ct)
    {
        var mensagem = $"{Prompts.Economias}\n\n{contexto}\n\nGastos médios por categoria (últimos meses):\n{Prompts.Dados(gastos)}";
        var (json, uso) = await GerarAsync(mensagem, Effort.Medium, Prompts.SchemaEconomias, ct);
        return new(Ler<ListaEconomias>(json).Sugestoes, uso);
    }

    public async Task<RespostaIA<IReadOnlyList<CategoriaProposta>>> SugerirCategoriasAsync(
        IReadOnlyList<TransacaoParaIA> transacoes, CancellationToken ct)
    {
        var mensagem = $"{Prompts.Categorias}\n\nTransações:\n{Prompts.Dados(transacoes)}";
        var (json, uso) = await GerarAsync(mensagem, Effort.Low, Prompts.SchemaCategorias, ct);
        var propostas = Ler<ListaCategorias>(json).Sugestoes
            .Where(s => Guid.TryParse(s.TransacaoId, out _))
            .Select(s => new CategoriaProposta(Guid.Parse(s.TransacaoId), s.CategoriaId, s.Porque))
            .ToList();
        return new(propostas, uso);
    }

    public async Task<RespostaIA<AnaliseProposta>> AnalisarMesAsync(string contexto, CancellationToken ct)
    {
        var (json, uso) = await GerarAsync($"{Prompts.Analise}\n\n{contexto}", Effort.Medium, Prompts.SchemaAnalise, ct);
        return new(Ler<AnaliseProposta>(json), uso);
    }

    public async Task<RespostaIA<string>> ResponderAsync(string contexto, string pergunta, CancellationToken ct)
    {
        var mensagem = $"{Prompts.Pergunta}\n\nContexto da pessoa:\n{contexto}\n\nPergunta:\n{pergunta}";
        var (texto, uso) = await GerarAsync(mensagem, Effort.Medium, schema: null, ct);
        return new(texto.Trim(), uso);
    }

    private async Task<(string Texto, UsoDaChamada Uso)> GerarAsync(string mensagem, Effort effort, object? schema, CancellationToken ct)
    {
        var parametros = new MessageCreateParams
        {
            Model = opcoes.Value.Modelo,
            MaxTokens = 16000,
            Betas = [BetaFallback],
            Fallbacks = new Default(),
            System = new List<BetaTextBlockParam>
            {
                new() { Text = Prompts.Sistema, CacheControl = new BetaCacheControlEphemeral() },
            },
            OutputConfig = schema is null
                ? new BetaOutputConfig { Effort = effort }
                : new BetaOutputConfig { Effort = effort, Format = new BetaJsonOutputFormat { Schema = Prompts.ComoSchema(schema) } },
            Messages = [new BetaUserMessageParam { Content = mensagem }],
        };

        BetaMessage resposta;
        try
        {
            resposta = await cliente.Obter().Beta.Messages.Create(parametros, cancellationToken: ct);
        }
        catch (Anthropic.Exceptions.AnthropicApiException e) when (e is Anthropic.Exceptions.AnthropicUnauthorizedException)
        {
            throw new IaIndisponivelException("A Claude API recusou a chave. Confira Anthropic:ApiKey.", e);
        }

        if (resposta.StopReason == "refusal")
            throw new IaRecusouException("A IA não pôde responder a este pedido.");

        var texto = string.Concat(resposta.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
        var u = resposta.Usage;
        var uso = new UsoDaChamada(resposta.Model.ToString(), u.InputTokens, u.OutputTokens,
            u.CacheReadInputTokens ?? 0, u.CacheCreationInputTokens ?? 0);
        return (texto, uso);
    }

    internal static T Ler<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Json) ?? throw new InvalidOperationException("A IA devolveu uma resposta vazia.");
}
