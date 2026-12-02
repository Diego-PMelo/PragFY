using System.Text.RegularExpressions;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.IA;

public sealed record EconomiaValidada(string CategoriaId, string Titulo, string Detalhe, decimal ValorAtual, decimal EconomiaMensal, Dificuldade Dificuldade);

/// <summary>
/// O que a IA devolve passa por aqui antes de chegar ao usuário: valores conferidos contra os dados,
/// categorias que existem e combinam com o sentido, textos com tamanho limitado.
/// </summary>
public static partial class ValidacaoIA
{
    public const int MaximoEconomias = 8;

    /// <summary>
    /// Mantém só sugestões de categorias com gasto real, sem cortar o essencial: a economia
    /// fica entre 1 real e o gasto atual da categoria. Uma sugestão por categoria.
    /// </summary>
    public static IReadOnlyList<EconomiaValidada> Economias(IEnumerable<EconomiaProposta> propostas, IReadOnlyList<GastoDaCategoria> gastos)
    {
        var porCategoria = gastos.ToDictionary(g => g.CategoriaId);
        return propostas
            .Where(p => porCategoria.ContainsKey(p.CategoriaId))
            .Where(p => CatalogoCategorias.Obter(p.CategoriaId) is { Tipo: TipoMovimento.Despesa, GrupoId: not CatalogoCategorias.Essencial and not CatalogoCategorias.Divida })
            .GroupBy(p => p.CategoriaId)
            .Select(g => g.First())
            .Select(p =>
            {
                var atual = decimal.Round(porCategoria[p.CategoriaId].MediaMensal, 2);
                var economia = decimal.Round(Math.Clamp(p.EconomiaMensal, 0, atual), 2);
                return new EconomiaValidada(p.CategoriaId, Cortar(p.Titulo, 80), Cortar(p.Detalhe, 400), atual, economia, p.Dificuldade);
            })
            .Where(e => e.EconomiaMensal >= 1)
            .OrderByDescending(e => e.EconomiaMensal)
            .Take(MaximoEconomias)
            .ToList();
    }

    /// <summary>Só categorias que existem, combinam com o sentido e para transações que foram pedidas.</summary>
    public static IReadOnlyList<CategoriaProposta> Categorias(IEnumerable<CategoriaProposta> propostas, IReadOnlyList<TransacaoParaIA> pedidas)
    {
        var porId = pedidas.ToDictionary(t => t.Id);
        return propostas
            .Where(p => porId.TryGetValue(p.TransacaoId, out var t) && Categorizador.CategoriaCombina(p.CategoriaId, t.Direcao))
            .GroupBy(p => p.TransacaoId)
            .Select(g => g.First() with { Porque = Cortar(g.First().Porque, 200) })
            .ToList();
    }

    public static string Cortar(string? texto, int maximo)
    {
        var t = (texto ?? "").Trim();
        return t.Length <= maximo ? t : t[..(maximo - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// Antes de mandar descrições bancárias para a IA: esconde sequências longas de números
    /// (CPF, conta, cartão, NSU). Nomes e números de documentos do usuário nunca são enviados.
    /// </summary>
    public static string Mascarar(string texto) => NumerosLongos().Replace(texto, "•••");

    [GeneratedRegex(@"\d[\d.\-/ ]{5,}\d")]
    private static partial Regex NumerosLongos();
}
