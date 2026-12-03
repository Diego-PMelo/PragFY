using PragFy.Domain.Categorias;

namespace PragFy.Domain.OpenFinance;

public sealed record TotalPorCategoria(string CategoriaId, decimal Total);

/// <summary>Quanto foi para um destino, o % do que entrou e as categorias dentro dele.</summary>
public sealed record TotalPorDestino(Destino Destino, decimal Total, decimal Percentual, IReadOnlyList<TotalPorCategoria> Categorias);

/// <param name="Emprestado">Dinheiro de empréstimo que entrou no mês: não é renda, mas explica o saldo da conta.</param>
/// <param name="Destinos">Para onde foi o que entrou: os destinos de gasto (o que saiu), o que foi investido e o que ficou na conta. Fecha com Entradas + Emprestado.</param>
public sealed record ResumoMensal(
    decimal Entradas, decimal Saidas, decimal Resultado, int Pendentes, IReadOnlyList<TotalPorCategoria> SaidasPorCategoria, decimal SaidasPrevistas,
    decimal Guardado)
{
    public decimal Emprestado { get; init; }

    /// <summary>O que foi para a caixinha e os investimentos no mês. <c>Guardado</c> é isto menos o <see cref="Resgatado"/>.</summary>
    public decimal Aplicado { get; init; }

    /// <summary>O que voltou da caixinha e dos investimentos para a conta no mês.</summary>
    public decimal Resgatado { get; init; }
    public IReadOnlyList<TotalPorCategoria> EntradasPorCategoria { get; init; } = [];
    public IReadOnlyList<TotalPorDestino> Destinos { get; init; } = [];
}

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
        var aplicado = aplicacoes.Where(t => t.Direcao == Direcao.Saida).Sum(t => t.Valor);
        var resgatado = aplicacoes.Where(t => t.Direcao == Direcao.Entrada).Sum(t => t.Valor);
        var guardado = aplicado - resgatado;

        var entradas = contam.Where(t => t.Direcao == Direcao.Entrada).Sum(t => t.Valor);
        var saidas = contam.Where(t => t.Direcao == Direcao.Saida).Sum(t => t.Valor);
        var porCategoria = contam.Where(t => t.Direcao == Direcao.Saida && t.CategoriaId is not null)
            .GroupBy(t => t.CategoriaId!)
            .Select(g => new TotalPorCategoria(g.Key, g.Sum(t => t.Valor)))
            .OrderByDescending(x => x.Total)
            .ToList();

        var emprestado = lista.Where(t => t.CategoriaId == CatalogoCategorias.EmprestimoRecebido && t.Direcao == Direcao.Entrada && !t.Prevista(hoje)).Sum(t => t.Valor);
        var entradasPorCategoria = contam.Where(t => t.Direcao == Direcao.Entrada)
            .GroupBy(t => t.CategoriaId ?? "")
            .Select(g => new TotalPorCategoria(g.Key, g.Sum(t => t.Valor)))
            .OrderByDescending(x => x.Total)
            .ToList();

        return new ResumoMensal(entradas, saidas, entradas - saidas, lista.Count(t => t.Pendente), porCategoria, previstas, guardado)
        {
            Emprestado = emprestado,
            Aplicado = aplicado,
            Resgatado = resgatado,
            EntradasPorCategoria = entradasPorCategoria,
            Destinos = MontarDestinos(entradas + emprestado, contam.Where(t => t.Direcao == Direcao.Saida), guardado),
        };
    }

    /// <summary>
    /// Divide o que entrou pelos destinos: os gastos de cada um, o que foi investido e o que ficou na conta (o resto).
    /// Os gastos sem categoria contam em Escolhas, com a categoria vazia, até o usuário classificar.
    /// </summary>
    public static IReadOnlyList<TotalPorDestino> MontarDestinos(decimal entrou, IEnumerable<Transacao> gastos, decimal guardado)
    {
        var porDestino = gastos
            .GroupBy(t => Categorias.Destinos.DaCategoria(t.CategoriaId) ?? Destino.Escolhas)
            .ToDictionary(g => g.Key, g => g.GroupBy(t => t.CategoriaId ?? "")
                .Select(c => new TotalPorCategoria(c.Key, c.Sum(t => t.Valor)))
                .OrderByDescending(c => c.Total)
                .ToList());
        return MontarDestinos(entrou, porDestino, guardado);
    }

    /// <summary>Mesma divisão, a partir dos totais por categoria de cada destino (o mês normal do plano usa esta).</summary>
    public static IReadOnlyList<TotalPorDestino> MontarDestinos(
        decimal entrou, IReadOnlyDictionary<Destino, List<TotalPorCategoria>> porDestino, decimal guardado)
    {
        decimal Pct(decimal v) => entrou > 0 ? decimal.Round(v / entrou * 100, 1) : 0;
        var lista = new List<TotalPorDestino>();
        decimal gasto = 0;
        foreach (var d in Categorias.Destinos.DeGasto)
        {
            var categorias = porDestino.TryGetValue(d, out var c) ? c : [];
            var total = categorias.Sum(x => x.Total);
            gasto += total;
            lista.Add(new(d, total, Pct(total), categorias));
        }
        lista.Add(new(Destino.Investido, guardado, Pct(guardado), []));
        var ficou = entrou - gasto - guardado;
        lista.Add(new(Destino.FicouNaConta, ficou, Pct(ficou), []));
        return lista;
    }
}
