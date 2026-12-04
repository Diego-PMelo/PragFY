using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.IA;

/// <summary>Tokens gastos numa chamada à IA. Base para medir o custo por usuário (docs/decisoes.md #1).</summary>
public sealed record UsoDaChamada(string Modelo, long TokensEntrada, long TokensSaida, long TokensCacheLidos, long TokensCacheCriados);

public sealed record RespostaIA<T>(T Valor, UsoDaChamada Uso);

// ── Leitura do diagnóstico ───────────────────────────────────────────────

public sealed record LeituraDiagnostico(string Titulo, string Resumo, IReadOnlyList<string> PontosDeAtencao, IReadOnlyList<string> OQueEstaBom, string PrimeiroPasso);

// ── Economias ────────────────────────────────────────────────────────────

public enum Dificuldade
{
    Facil = 1,
    Medio = 2,
    Dificil = 3,
}

/// <summary>Gasto médio de uma categoria, calculado pelo código, com exemplos de descrições.</summary>
public sealed record GastoDaCategoria(string CategoriaId, string Nome, string Grupo, decimal MediaMensal, int QuantidadeNoPeriodo, IReadOnlyList<string> Exemplos);

/// <summary>Sugestão como a IA devolve: a categoria e quanto dá para economizar. O código confere tudo.</summary>
public sealed record EconomiaProposta(string CategoriaId, string Titulo, string Detalhe, decimal EconomiaMensal, Dificuldade Dificuldade);

// ── Categorização das pendentes ──────────────────────────────────────────

public sealed record TransacaoParaIA(Guid Id, string Descricao, decimal Valor, Direcao Direcao, string? CategoriaDoBanco, string Data);

public sealed record CategoriaProposta(Guid TransacaoId, string CategoriaId, string Porque);

// ── Análise mensal ───────────────────────────────────────────────────────

public sealed record AnaliseProposta(string Titulo, string Texto, IReadOnlyList<string> Mudancas, string ProximoMes);

/// <summary>
/// As tarefas de IA do PragFy. Toda entrada já vem com os números calculados pelo código;
/// a IA explica, interpreta e sugere, nunca calcula (docs/arquitetura.md).
/// </summary>
public interface IAssistenteIA
{
    bool Configurado { get; }

    /// <param name="contexto">Situação, fase, dívidas e respostas do diagnóstico, em texto estruturado.</param>
    Task<RespostaIA<LeituraDiagnostico>> LerDiagnosticoAsync(string contexto, CancellationToken ct);

    Task<RespostaIA<IReadOnlyList<EconomiaProposta>>> SugerirEconomiasAsync(string contexto, IReadOnlyList<GastoDaCategoria> gastos, CancellationToken ct);

    Task<RespostaIA<IReadOnlyList<CategoriaProposta>>> SugerirCategoriasAsync(IReadOnlyList<TransacaoParaIA> transacoes, CancellationToken ct);

    Task<RespostaIA<AnaliseProposta>> AnalisarMesAsync(string contexto, CancellationToken ct);

    Task<RespostaIA<string>> ResponderAsync(string contexto, string pergunta, CancellationToken ct);
}

/// <summary>Análises mensais em lote (Batch API: metade do preço, resultado em até 24 horas).</summary>
public interface ILoteDeAnalises
{
    /// <returns>Identificador do lote no provedor.</returns>
    Task<string> CriarAsync(IReadOnlyList<(string Id, string Contexto)> pedidos, CancellationToken ct);

    /// <returns>Nulo enquanto o lote não terminou; senão, a análise de cada pedido (nula se falhou).</returns>
    Task<IReadOnlyList<(string Id, RespostaIA<AnaliseProposta>? Resposta)>?> ObterResultadosAsync(string loteId, CancellationToken ct);
}

/// <summary>A chave da IA não está configurada.</summary>
public sealed class IaIndisponivelException(string mensagem, Exception? interna = null) : Exception(mensagem, interna);

/// <summary>A IA recusou responder (filtros de segurança do provedor).</summary>
public sealed class IaRecusouException(string mensagem) : Exception(mensagem);

/// <summary>O usuário desligou a IA nas configurações do app.</summary>
public sealed class IaDesligadaException() : Exception("A IA está desligada nas suas configurações.");
