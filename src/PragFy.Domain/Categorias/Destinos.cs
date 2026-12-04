namespace PragFy.Domain.Categorias;

/// <summary>
/// Para onde vai o dinheiro que entra. É a visão que o app mostra primeiro, com o % de cada destino sobre o que entrou;
/// as categorias ficam no segundo nível. O app mostra Entrou, Saiu (os destinos de gasto) e Investido.
/// </summary>
public enum Destino
{
    /// <summary>O essencial: moradia, contas da casa, mercado, transporte, saúde, celular, educação (fora o que foi pago no débito).</summary>
    ContasDaVida = 1,

    /// <summary>O que ainda não tem destino próprio: restaurantes, lazer, roupas e apostas pagos sem ser no débito.</summary>
    Outros = 2,

    /// <summary>Parcelas, juros, tarifas e o pagamento da fatura do cartão.</summary>
    Dividas = 3,

    /// <summary>O que foi para a caixinha e os investimentos, menos o que voltou. Não é gasto: o dinheiro continua do usuário.</summary>
    Investido = 4,

    /// <summary>Pix e TED, para pessoas e empresas, e as compras no débito (mercado, farmácia, restaurantes, lazer, roupas...), fora os serviços online.</summary>
    Transacoes = 6,

    /// <summary>Serviços online conhecidos: delivery, transporte por app, streaming, apps e jogos, compras online.</summary>
    Servicos = 7,

    /// <summary>
    /// O que sobrou na conta (negativo: saiu mais do que entrou). O mês real não mostra; no plano, é a sobra do mês normal.
    /// </summary>
    FicouNaConta = 5,
}

public static class Destinos
{
    /// <summary>Os destinos de gasto, na ordem em que aparecem.</summary>
    public static readonly Destino[] DeGasto = [Destino.ContasDaVida, Destino.Servicos, Destino.Transacoes, Destino.Outros, Destino.Dividas];

    public static Destino? DoGrupo(string? grupoId) => grupoId switch
    {
        CatalogoCategorias.Essencial => Destino.ContasDaVida,
        CatalogoCategorias.Servicos => Destino.Servicos,
        CatalogoCategorias.Ajustavel or CatalogoCategorias.Risco => Destino.Outros,
        CatalogoCategorias.CustoDinheiro or CatalogoCategorias.Divida => Destino.Dividas,
        CatalogoCategorias.Transacoes => Destino.Transacoes,
        _ => null,
    };

    /// <summary>
    /// O destino de uma saída, como o dinheiro saiu da conta. A compra no cartão fica de fora (é dívida até a fatura
    /// ser paga) e o pagamento da fatura vai para Dívidas. A compra no débito que não é serviço online vai
    /// para Transações. Nulo para entradas e para o que só muda de lugar.
    /// </summary>
    public static Destino? DaTransacao(OpenFinance.Transacao t)
    {
        // A compra no cartão ainda não saiu da conta: é dívida até a fatura ser paga, e o que sai é o pagamento
        if (t.NoCartao || t.Direcao != OpenFinance.Direcao.Saida) return null;
        if (t.CategoriaId == CatalogoCategorias.FaturaCartao) return Destino.Dividas;
        var destino = DaCategoria(t.CategoriaId);
        // No débito, o que não é serviço online (bar, mercado, farmácia, lazer, roupa, outros) é uma transação, como o Pix
        return destino is Destino.Outros or Destino.ContasDaVida && t.Meio == OpenFinance.TransferenciaEntrePessoas.Debito
            ? Destino.Transacoes
            : destino;
    }

    /// <summary>
    /// O destino de um gasto pela categoria, sem olhar o meio (ver <see cref="DaTransacao"/>). Sem categoria (ainda a classificar), conta em Outros até o usuário dizer o que é.
    /// Nulo para receitas e para o que só muda de lugar.
    /// </summary>
    public static Destino? DaCategoria(string? categoriaId)
    {
        if (categoriaId is null) return Destino.Outros;
        var c = CatalogoCategorias.Obter(categoriaId);
        return c?.Tipo == TipoMovimento.Despesa ? DoGrupo(c.GrupoId) ?? Destino.Outros : null;
    }
}
