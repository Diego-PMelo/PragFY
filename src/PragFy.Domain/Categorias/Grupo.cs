namespace PragFy.Domain.Categorias;

/// <summary>
/// Agrupa as categorias de despesa pelo papel que elas têm no orçamento.
/// É o que permite à IA sugerir economias sem mexer no essencial.
/// </summary>
public sealed class Grupo
{
    public required string Id { get; init; }
    public required string Nome { get; init; }
    public required string Descricao { get; init; }

    /// <summary>Cor em hexadecimal (#rrggbb), a mesma do protótipo.</summary>
    public required string Cor { get; init; }

    public int Ordem { get; init; }
}
