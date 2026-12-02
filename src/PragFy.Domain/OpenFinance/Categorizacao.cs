using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PragFy.Domain.Categorias;

namespace PragFy.Domain.OpenFinance;

public static partial class NormalizacaoDescricao
{
    /// <summary>
    /// Chave estável de uma descrição bancária para as regras do usuário:
    /// minúsculas, sem acentos, sem números (datas, NSU, parcelas) e com espaços únicos.
    /// "PIX RECEBIDO J SILVA 21/11" e "Pix recebido J Silva 05/12" viram "pix recebido j silva".
    /// </summary>
    public static string Chave(string descricao)
    {
        var semAcento = new StringBuilder(descricao.Length);
        foreach (var c in descricao.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                semAcento.Append(c);

        var texto = semAcento.ToString().ToLowerInvariant();
        texto = Numeros().Replace(texto, " ");
        texto = NaoLetras().Replace(texto, " ");
        return Espacos().Replace(texto, " ").Trim();
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex Numeros();

    [GeneratedRegex(@"[^a-z* ]")]
    private static partial Regex NaoLetras();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();
}

/// <summary>
/// Converte a categoria do agregador (Pluggy) numa categoria do PragFy, pela descrição.
/// Só mapeia o que é inequívoco; o resto fica pendente para o usuário classificar.
/// A lista é ajustada com dados reais: a categoria original fica salva em cada transação.
/// </summary>
public static class MapeamentoCategoriaAgregador
{
    private sealed record Regra(string[] Termos, string? Entrada, string? Saida);

    // Termos comparados com a descrição normalizada (inglês da Pluggy e português)
    private static readonly Regra[] Regras =
    [
        // Transferências entre contas próprias e cartão: nem receita nem despesa
        new(["same ownership", "mesma titularidade", "entre contas"], CatalogoCategorias.EntreContas, CatalogoCategorias.EntreContas),
        new(["credit card payment", "pagamento de cartao", "pagamento de fatura"], CatalogoCategorias.FaturaCartao, CatalogoCategorias.FaturaCartao),
        new(["investment", "investimento", "fixed income", "renda fixa", "savings", "poupanca"], CatalogoCategorias.Investimentos, CatalogoCategorias.Investimentos),

        // Receitas
        new(["salary", "salario", "pro labore", "payroll"], "salario", null),
        new(["retirement", "aposentadoria", "government aid", "benefit", "beneficio", "auxilio"], "beneficios", null),
        new(["interest received", "rendimento", "dividend", "proceeds"], "rendimentos", null),

        // Custo do dinheiro e risco
        new(["interests charged", "interest charged", "juros", "late payment"], null, "juros"),
        new(["bank fees", "tarifa", "account fees", "fees"], null, "tarifas"),
        new(["gambling", "betting", "aposta", "lottery", "loteria"], null, "apostas"),
        new(["loan", "emprestimo", "financing", "financiamento"], null, "parcelas"),

        // Essencial
        new(["rent", "aluguel", "housing", "moradia", "condominium", "condominio"], null, "moradia"),
        // Transporte antes de "contas": "gas station" é posto, não gás de cozinha
        new(["public transportation", "transporte publico", "gas station", "gas stations", "fuel", "combustivel", "parking", "estacionamento", "toll", "pedagio"], null, "transporte"),
        new(["electricity", "energia", "water", "agua", "utilities", "gas", "sewage"], null, "contas"),
        new(["groceries", "supermarket", "supermarkets", "supermercado", "mercado"], null, "mercado"),
        new(["pharmacy", "farmacia", "health", "saude", "hospital", "clinic", "dentist", "medical"], null, "saude"),
        new(["telecommunications", "telecom", "internet", "mobile", "celular", "phone"], null, "celular"),
        new(["education", "educacao", "school", "escola", "university", "course", "curso"], null, "educacao"),

        // Dá para ajustar
        new(["food delivery", "delivery", "restaurant", "restaurante", "eating out", "fast food", "lanche"], null, "delivery"),
        new(["taxi", "ride hailing", "ride sharing", "mobility app"], null, "apps"),
        new(["streaming", "subscription", "assinatura", "digital services", "video", "music"], null, "assinaturas"),
        new(["entertainment", "leisure", "lazer", "travel", "viagem", "hotel", "tickets", "games"], null, "lazer"),
        new(["clothing", "vestuario", "apparel", "roupas", "shoes"], null, "vestuario"),
    ];

    /// <summary>Categoria do PragFy para a categoria do agregador, ou nulo se não for inequívoco.</summary>
    public static string? Mapear(string? categoriaAgregador, Direcao direcao)
    {
        if (string.IsNullOrWhiteSpace(categoriaAgregador)) return null;
        var texto = " " + NormalizacaoDescricao.Chave(categoriaAgregador) + " ";

        foreach (var r in Regras)
        {
            // Só termos inteiros: "gas" não pode casar com "gasolina"
            if (!r.Termos.Any(t => texto.Contains(" " + t + " ")))
                continue;
            return direcao == Direcao.Entrada ? r.Entrada : r.Saida;
        }
        return null;
    }
}

/// <summary>Toda transação passa por aqui: regra do usuário → agregador → pendente.</summary>
public static class Categorizador
{
    public static (string? CategoriaId, OrigemCategoria? Origem) Categorizar(
        Transacao t, IReadOnlyDictionary<(string Chave, Direcao Direcao), string> regrasDoUsuario)
    {
        // 1. O que o usuário pediu para lembrar vale mais que qualquer mapeamento automático
        if (regrasDoUsuario.TryGetValue((t.ChaveDescricao, t.Direcao), out var daRegra))
            return (daRegra, OrigemCategoria.Regra);

        // 2. Categoria do agregador, quando inequívoca
        var doAgregador = MapeamentoCategoriaAgregador.Mapear(t.CategoriaAgregador, t.Direcao);
        if (doAgregador is not null && CategoriaCombina(doAgregador, t.Direcao))
            return (doAgregador, OrigemCategoria.Agregador);

        // 3. Pendente: o usuário classifica em "A classificar"
        return (null, null);
    }

    /// <summary>Entrada só aceita receita ou transferência; saída só aceita despesa ou transferência.</summary>
    public static bool CategoriaCombina(string categoriaId, Direcao direcao) =>
        CatalogoCategorias.Obter(categoriaId)?.Tipo switch
        {
            TipoMovimento.Transferencia => true,
            TipoMovimento.Receita => direcao == Direcao.Entrada,
            TipoMovimento.Despesa => direcao == Direcao.Saida,
            _ => false,
        };
}
