using Anthropic.Models.Messages;
using Anthropic.Models.Messages.Batches;
using Microsoft.Extensions.Options;
using PragFy.Domain.IA;

namespace PragFy.Infrastructure.IA;

/// <summary>
/// Análises mensais pela Batch API da Claude: metade do preço, resultado em até 24 horas.
/// Um pedido por usuário, identificado pelo id do usuário.
/// </summary>
public sealed class LoteDeAnalisesClaude(ClienteAnthropic cliente, IOptions<OpcoesAnthropic> opcoes) : ILoteDeAnalises
{
    public async Task<string> CriarAsync(IReadOnlyList<(string Id, string Contexto)> pedidos, CancellationToken ct)
    {
        var lote = await cliente.Obter().Messages.Batches.Create(new BatchCreateParams
        {
            Requests = pedidos.Select(p => new Request
            {
                CustomID = p.Id,
                Params = new Params
                {
                    Model = opcoes.Value.Modelo,
                    MaxTokens = 16000,
                    System = new List<TextBlockParam> { new() { Text = Prompts.Sistema, CacheControl = new CacheControlEphemeral() } },
                    OutputConfig = new OutputConfig
                    {
                        Effort = Effort.Medium,
                        Format = new JsonOutputFormat { Schema = Prompts.ComoSchema(Prompts.SchemaAnalise) },
                    },
                    Messages = [new UserMessageParam { Content = $"{Prompts.Analise}\n\n{p.Contexto}" }],
                },
            }).ToList(),
        }, cancellationToken: ct);
        return lote.ID;
    }

    public async Task<IReadOnlyList<(string Id, RespostaIA<AnaliseProposta>? Resposta)>?> ObterResultadosAsync(string loteId, CancellationToken ct)
    {
        var lote = await cliente.Obter().Messages.Batches.Retrieve(loteId, cancellationToken: ct);
        if (lote.ProcessingStatus != "ended")
            return null;

        var resultados = new List<(string, RespostaIA<AnaliseProposta>?)>();
        await foreach (var item in cliente.Obter().Messages.Batches.ResultsStreaming(loteId, cancellationToken: ct))
        {
            RespostaIA<AnaliseProposta>? resposta = null;
            if (item.Result.TryPickSucceeded(out var ok) && ok.Message.StopReason != "refusal")
            {
                var texto = string.Concat(ok.Message.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
                var u = ok.Message.Usage;
                resposta = new(AssistenteClaude.Ler<AnaliseProposta>(texto),
                    new UsoDaChamada(ok.Message.Model.ToString(), u.InputTokens, u.OutputTokens, u.CacheReadInputTokens ?? 0, u.CacheCreationInputTokens ?? 0));
            }
            resultados.Add((item.CustomID, resposta));
        }
        return resultados;
    }
}
