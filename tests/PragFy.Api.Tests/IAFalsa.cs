using PragFy.Domain.Categorias;
using System.Collections.Concurrent;
using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;

namespace PragFy.Api.Tests;

/// <summary>
/// IA de mentira: devolve respostas fixas, inclusive algumas erradas de propósito,
/// para provar que a validação do código segura o que a IA inventar.
/// </summary>
internal sealed class IAFalsa : IAssistenteIA, ILoteDeAnalises
{
    public bool Configurado { get; set; } = true;
    public ConcurrentBag<string> Contextos { get; } = [];
    public List<(string Id, string Contexto)> UltimoLote { get; } = [];

    private static readonly UsoDaChamada Uso = new("claude-opus-5-5", 1000, 300, 800, 0);

    public Task<RespostaIA<LeituraDiagnostico>> LerDiagnosticoAsync(string contexto, CancellationToken ct)
    {
        Contextos.Add(contexto);
        return Task.FromResult(new RespostaIA<LeituraDiagnostico>(new(
            "Os juros estão comendo sua renda",
            "Você paga só o mínimo do cartão e a dívida não diminui. Primeiro, parar a dívida cara.",
            ["Rotativo a cerca de 15% ao mês"], ["Você não atrasa as contas da casa"], "Ligue para o banco e peça para parcelar a fatura."), Uso));
    }

    public Task<RespostaIA<IReadOnlyList<EconomiaProposta>>> SugerirEconomiasAsync(string contexto, IReadOnlyList<GastoDaCategoria> gastos, CancellationToken ct)
    {
        Contextos.Add(contexto);
        IReadOnlyList<EconomiaProposta> propostas =
        [
            new("apostas", "Parar com as apostas", "R$ 80 em sites de apostas no mês.", 80m, Dificuldade.Dificil),
            new(CatalogoCategorias.DeliveryApp, "Pedir delivery menos vezes", "Trocar metade por marmita.", 9999m, Dificuldade.Medio),   // maior que o gasto
            new("mercado", "Cortar o mercado", "Essencial não se corta.", 100m, Dificuldade.Facil),              // essencial
        ];
        return Task.FromResult(new RespostaIA<IReadOnlyList<EconomiaProposta>>(propostas, Uso));
    }

    public Task<RespostaIA<IReadOnlyList<CategoriaProposta>>> SugerirCategoriasAsync(IReadOnlyList<TransacaoParaIA> transacoes, CancellationToken ct)
    {
        IReadOnlyList<CategoriaProposta> propostas = transacoes
            .Select(t => new CategoriaProposta(t.Id, t.Direcao == Direcao.Entrada ? "bicos" : "vestuario", "Parece com as anteriores."))
            .Append(new CategoriaProposta(transacoes[0].Id, "nao-existe", "Inválida"))
            .ToList();
        return Task.FromResult(new RespostaIA<IReadOnlyList<CategoriaProposta>>(propostas, Uso));
    }

    public Task<RespostaIA<AnaliseProposta>> AnalisarMesAsync(string contexto, CancellationToken ct)
    {
        Contextos.Add(contexto);
        return Task.FromResult(new RespostaIA<AnaliseProposta>(Analise, Uso));
    }

    public Task<RespostaIA<string>> ResponderAsync(string contexto, string pergunta, CancellationToken ct)
    {
        Contextos.Add(contexto + "\n" + pergunta);
        return Task.FromResult(new RespostaIA<string>("O rotativo é quando você paga menos que o total da fatura.", Uso));
    }

    public Task<string> CriarAsync(IReadOnlyList<(string Id, string Contexto)> pedidos, CancellationToken ct)
    {
        UltimoLote.Clear();
        UltimoLote.AddRange(pedidos);
        return Task.FromResult("lote-falso-1");
    }

    public Task<IReadOnlyList<(string Id, RespostaIA<AnaliseProposta>? Resposta)>?> ObterResultadosAsync(string loteId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<(string, RespostaIA<AnaliseProposta>?)>?>(
            UltimoLote.Select(p => (p.Id, (RespostaIA<AnaliseProposta>?)new RespostaIA<AnaliseProposta>(Analise, Uso))).ToList());

    private static readonly AnaliseProposta Analise = new("Os juros caíram", "Você cortou o delivery pela metade.", ["Delivery caiu R$ 70"], "Ver se o cheque especial foi quitado.");
}
