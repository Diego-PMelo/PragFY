namespace PragFy.Domain.Categorias;

public enum TipoMovimento
{
    Receita = 1,
    Despesa = 2,

    /// <summary>
    /// Dinheiro que só muda de lugar entre contas do próprio usuário (pagamento da fatura,
    /// transferência entre contas, aplicação e resgate). Não conta como receita nem despesa,
    /// senão a compra no cartão e o pagamento da fatura contariam duas vezes.
    /// </summary>
    Transferencia = 3,
}

/// <summary>
/// Categoria de uma transação. Toda transação do PragFy precisa ter uma.
/// Despesas sempre pertencem a um <see cref="Grupo"/>; receitas e transferências não têm grupo.
/// </summary>
public sealed class Categoria
{
    public required string Id { get; init; }
    public required string Nome { get; init; }
    public required TipoMovimento Tipo { get; init; }

    /// <summary>Grupo da despesa. Nulo para receitas.</summary>
    public string? GrupoId { get; init; }

    /// <summary>Cor em hexadecimal (#rrggbb), a mesma do protótipo.</summary>
    public required string Cor { get; init; }

    /// <summary>Nome do ícone, no padrão do protótipo (Bootstrap Icons).</summary>
    public required string Icone { get; init; }

    public int Ordem { get; init; }

    /// <summary>
    /// Renda extraordinária (13º, férias, FGTS): entra no mês em que caiu, mas não no mês típico do plano.
    /// Vem do catálogo; não fica no banco.
    /// </summary>
    public bool Extra { get; init; }

    /// <summary>
    /// Entrada que conta no mês em que caiu, mas não no mês normal do plano e não é sugerida como renda extra:
    /// o dinheiro de um empréstimo. Vem do catálogo; não fica no banco.
    /// </summary>
    public bool ForaDoPlano { get; init; }
}
