using PragFy.Domain.Categorias;

namespace PragFy.Domain.OpenFinance;

public sealed record TotalPorCategoria(string CategoriaId, decimal Total);

public sealed record ResumoMensal(
    decimal Entradas, decimal Saidas, decimal Resultado, int Pendentes, IReadOnlyList<TotalPorCategoria> SaidasPorCategoria, decimal SaidasPrevistas,
    decimal Guardado);

/// <summary>
/// Resumo do mês. Transferências (fatura, entre contas, aplicações) ficam de fora para não contar
/// o mesmo dinheiro duas vezes. Pendentes entram pelo sentido, até o usuário classificar.
/// Parcelas futuras do cartão (data depois de <c>hoje</c>) também ficam de fora: só contam quando chegar o dia.
/// </summary>
public static class CalculoResumoMensal
{
    public static ResumoMensal Calcular(IEnumerable<Transacao> transacoes, DateOnly? hoje = null)
    {
        var lista = transacoes.ToList();
        var naoSaoTransferencia = lista.Where(t => t.CategoriaId is null || CatalogoCategorias.Obter(t.CategoriaId)?.Tipo != TipoMovimento.Transferencia).ToList();
        var contam = naoSaoTransferencia.Where(t => !t.Prevista(hoje)).ToList();
        var previstas = naoSaoTransferencia.Where(t => t.Prevista(hoje) && t.Direcao == Direcao.Saida).Sum(t => t.Valor);

        // Quanto foi para a caixinha e investimentos, menos o que voltou (negativo: resgatou mais do que guardou).
        // Não é gasto, mas saiu da conta: é o que explica o saldo cair sem "Saiu".
        var aplicacoes = lista.Where(t => t.CategoriaId == CatalogoCategorias.Investimentos && !t.Prevista(hoje)).ToList();
        var guardado = aplicacoes.Where(t => t.Direcao == Direcao.Saida).Sum(t => t.Valor)
                       - aplicacoes.Where(t => t.Direcao == Direcao.Entrada).Sum(t => t.Valor);

        var entradas = contam.Where(t => t.Direcao == Direcao.Entrada).Sum(t => t.Valor);
        var saidas = contam.Where(t => t.Direcao == Direcao.Saida).Sum(t => t.Valor);
        var porCategoria = contam.Where(t => t.Direcao == Direcao.Saida && t.CategoriaId is not null)
            .GroupBy(t => t.CategoriaId!)
            .Select(g => new TotalPorCategoria(g.Key, g.Sum(t => t.Valor)))
            .OrderByDescending(x => x.Total)
            .ToList();

        return new ResumoMensal(entradas, saidas, entradas - saidas, lista.Count(t => t.Pendente), porCategoria, previstas, guardado);
    }
}
