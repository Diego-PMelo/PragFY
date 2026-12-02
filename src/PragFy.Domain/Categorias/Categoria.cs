namespace PragFy.Domain.Categorias;

public enum TipoMovimento
{
    Receita = 1,
    Despesa = 2,
}

/// <summary>
/// Categoria de uma transação. Toda transação do PragFy precisa ter uma.
/// Despesas sempre pertencem a um <see cref="Grupo"/>; receitas não têm grupo.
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
}
