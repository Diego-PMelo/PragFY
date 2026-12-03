namespace PragFy.Domain.Categorias;

/// <summary>
/// Para onde vai o dinheiro que entra. É a visão que o app mostra primeiro, com o % de cada destino sobre o que entrou;
/// as categorias ficam no segundo nível. O app mostra Entrou, Saiu (os destinos de gasto) e Investido.
/// </summary>
public enum Destino
{
    /// <summary>O essencial: moradia, contas da casa, mercado, transporte, saúde, celular, educação.</summary>
    ContasDaVida = 1,

    /// <summary>O que ainda não tem destino próprio: restaurantes, lazer, roupas, compras no débito, apostas.</summary>
    Outros = 2,

    /// <summary>Parcelas, juros e tarifas.</summary>
    Dividas = 3,

    /// <summary>O que foi para a caixinha e os investimentos, menos o que voltou. Não é gasto: o dinheiro continua do usuário.</summary>
    Investido = 4,

    /// <summary>Pix e TED, para pessoas e empresas.</summary>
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
    /// O destino de um gasto pela categoria. Sem categoria (ainda a classificar), conta em Outros até o usuário dizer o que é.
    /// Nulo para receitas e para o que só muda de lugar.
    /// </summary>
    public static Destino? DaCategoria(string? categoriaId)
    {
        if (categoriaId is null) return Destino.Outros;
        var c = CatalogoCategorias.Obter(categoriaId);
        return c?.Tipo == TipoMovimento.Despesa ? DoGrupo(c.GrupoId) ?? Destino.Outros : null;
    }
}
