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

/// <summary>Uma linha das tabelas de categorização: termos e a categoria para cada sentido (nulo = não se aplica).</summary>
internal sealed record RegraDeTermos(string[] Termos, string? Entrada, string? Saida)
{
    public string? Categoria(Direcao direcao) => direcao == Direcao.Entrada ? Entrada : Saida;
}

/// <summary>Busca de termos inteiros num texto: "gas" não casa com "gasolina", "bar" não casa com "barateiro".</summary>
internal static class BuscaDeTermos
{
    /// <summary>Texto normalizado, com o "*" das maquininhas ("PG *CATARSE") virando espaço, entre espaços.</summary>
    public static string Preparar(string texto) =>
        " " + string.Join(' ', NormalizacaoDescricao.Chave(texto).Split([' ', '*'], StringSplitOptions.RemoveEmptyEntries)) + " ";

    public static bool Contem(string preparado, string termo) => preparado.Contains(" " + termo + " ", StringComparison.Ordinal);

    /// <summary>Primeira regra com algum termo no texto e com categoria para o sentido.</summary>
    public static string? Primeira(IEnumerable<RegraDeTermos> regras, string preparado, Direcao direcao, Func<string, string, bool> contem) =>
        regras.Where(r => r.Categoria(direcao) is not null && r.Termos.Any(t => contem(preparado, t)))
              .Select(r => r.Categoria(direcao))
              .FirstOrDefault();
}

/// <summary>
/// Converte a categoria do agregador (Pluggy) numa categoria do PragFy, pelo nome dela.
/// A lista é ajustada com dados reais: a categoria original fica salva em cada transação.
/// </summary>
public static class MapeamentoCategoriaAgregador
{
    // Termos comparados com o nome normalizado (inglês da Pluggy e português); plural com "s" ou "es" também vale
    private static readonly RegraDeTermos[] Especificas =
    [
        // Transferências entre contas próprias e cartão: nem receita nem despesa
        new(["same person transfer", "transfer internal", "same ownership", "mesma titularidade", "entre contas"], CatalogoCategorias.EntreContas, CatalogoCategorias.EntreContas),
        new(["credit card payment", "pagamento de cartao", "pagamento de fatura"], CatalogoCategorias.FaturaCartao, CatalogoCategorias.FaturaCartao),
        new(["investment", "investimento", "fixed income", "renda fixa", "savings", "poupanca"], CatalogoCategorias.Investimentos, CatalogoCategorias.Investimentos),

        // Receitas
        new(["salary", "salario", "pro labore", "payroll"], "salario", null),
        new(["retirement", "aposentadoria", "government aid", "benefit", "beneficio", "auxilio"], "beneficios", null),
        new(["interest received", "rendimento", "dividend", "proceeds"], "rendimentos", null),
        new(["cashback", "refund", "reembolso"], "outrasrec", null),

        // Custo do dinheiro e risco
        new(["interests charged", "interest charged", "juros", "late payment"], null, "juros"),
        new(["bank fees", "tarifa", "account fees", "fees", "tax on financial operations", "iof"], null, "tarifas"),
        new(["gambling", "betting", "aposta", "lottery", "loteria"], null, "apostas"),
        // Crédito com categoria de empréstimo é o dinheiro do empréstimo entrando; débito é a parcela
        new(["loan", "emprestimo", "financing", "financiamento"], CatalogoCategorias.EmprestimoRecebido, "parcelas"),

        // Essencial
        new(["rent", "aluguel", "housing", "moradia", "condominium", "condominio"], null, "moradia"),
        // Transporte antes de "contas": "gas station" é posto, não gás de cozinha
        new(["public transportation", "transporte publico", "gas station", "fuel", "combustivel", "parking", "estacionamento", "toll", "pedagio"], null, "transporte"),
        new(["electricity", "energia", "water", "agua", "utilities", "gas", "sewage"], null, "contas"),
        new(["groceries", "supermarket", "supermercado", "mercado"], null, "mercado"),
        new(["pharmacy", "farmacia", "health", "healthcare", "saude", "hospital", "clinic", "dentist", "medical"], null, "saude"),
        new(["telecommunications", "telecom", "internet", "mobile", "celular", "phone"], null, "celular"),
        new(["education", "educacao", "school", "escola", "university", "course", "curso"], null, "educacao"),

        // Serviços online
        new(["food delivery"], null, CatalogoCategorias.DeliveryApp),
        new(["taxi", "ride hailing", "ride sharing", "mobility app"], null, CatalogoCategorias.TransporteApp),
        new(["video streaming", "music streaming", "streaming", "video", "music"], null, CatalogoCategorias.Streaming),
        new(["digital services", "subscription", "assinatura"], null, CatalogoCategorias.AppsEJogos),
        new(["online shopping", "e commerce", "ecommerce", "marketplace"], null, CatalogoCategorias.ComprasOnline),

        // Dá para ajustar
        new(["delivery", "restaurant", "restaurante", "eating out", "fast food", "lanche"], null, CatalogoCategorias.Restaurantes),
        new(["entertainment", "leisure", "lazer", "travel", "viagem", "hotel", "ticket", "game", "airport", "airline",
             "accomodation", "accommodation", "lodging", "tourism", "cinema", "theater", "concert"], null, "lazer"),
        new(["clothing", "vestuario", "apparel", "roupa", "shoe"], null, "vestuario"),
    ];

    // Categorias da Pluggy que só dizem "foi uma compra". Valem depois das regras pela descrição.
    private static readonly RegraDeTermos[] Genericas =
    [
        // Entrada de compra é estorno ou crédito da loja
        new(["shopping"], "outrasrec", "outros"),
    ];

    /// <summary>Categoria do PragFy para uma categoria específica do agregador, ou nulo se não houver.</summary>
    public static string? Mapear(string? categoriaAgregador, Direcao direcao) =>
        string.IsNullOrWhiteSpace(categoriaAgregador)
            ? null
            : BuscaDeTermos.Primeira(Especificas, BuscaDeTermos.Preparar(categoriaAgregador), direcao, ContemComPlural);

    /// <summary>
    /// Último recurso para o que o agregador reconheceu como compra mas não detalhou ("Shopping", "Services", "Houseware"...):
    /// gasto vira "Outros gastos", que o usuário pode trocar. Transferência que não deu para reconhecer
    /// ("Pagamento de pix", sem nome) continua pendente: só o usuário sabe o que foi.
    /// </summary>
    public static string? MapearGenerica(string? categoriaAgregador, Direcao direcao)
    {
        if (string.IsNullOrWhiteSpace(categoriaAgregador)) return null;
        var texto = BuscaDeTermos.Preparar(categoriaAgregador);
        var generica = BuscaDeTermos.Primeira(Genericas, texto, direcao, ContemComPlural);
        if (generica is not null) return generica;

        var transferencia = BuscaDeTermos.Contem(texto, "transfer") || BuscaDeTermos.Contem(texto, "transfers")
                            || BuscaDeTermos.Contem(texto, "transferencia") || BuscaDeTermos.Contem(texto, "pix");
        return direcao == Direcao.Saida && !transferencia ? "outros" : null;
    }

    private static bool ContemComPlural(string texto, string termo) =>
        BuscaDeTermos.Contem(texto, termo) || BuscaDeTermos.Contem(texto, termo + "s") || BuscaDeTermos.Contem(texto, termo + "es");
}

/// <summary>
/// Categoria pela descrição da transação, para o que a categoria do agregador não resolve:
/// operações do banco (fatura, aplicação, IOF, reembolso) e estabelecimentos conhecidos.
/// </summary>
public static partial class RegrasDescricao
{
    /// <summary>Operações do próprio banco. Valem antes da categoria do agregador, que costuma errar nelas.</summary>
    private static readonly RegraDeTermos[] Operacoes =
    [
        new(TermosDaFatura(), CatalogoCategorias.FaturaCartao, CatalogoCategorias.FaturaCartao),
        new(["aplicacao", "resgate", "rdb", "cdb", "lci", "lca", "tesouro direto", "poupanca", "caixinha", "caixinhas",
             "dinheiro guardado", "dinheiro resgatado"], CatalogoCategorias.Investimentos, CatalogoCategorias.Investimentos),
        // Pix no crédito: o cartão põe o valor na conta para o Pix sair
        new(["valor adicionado na conta por cartao de credito", "transferencia entre contas", "entre contas", "mesma titularidade"],
            CatalogoCategorias.EntreContas, CatalogoCategorias.EntreContas),
        new(["emprestimo recebido", "credito de emprestimo", "liberacao de emprestimo", "emprestimo contratado", "valor do emprestimo",
             "credito pessoal liberado"], CatalogoCategorias.EmprestimoRecebido, null),
        new(["iof", "tarifa", "tarifas", "anuidade", "cesta de servicos", "taxa de manutencao"], null, "tarifas"),
        new(["juros", "encargos", "multa por atraso"], null, "juros"),
        new(["reembolso", "estorno", "devolucao", "cashback", "restituicao", "receita federal"], "outrasrec", null),
        new(["rendimento", "rendimentos", "dividendos", "juros sobre capital"], "rendimentos", null),
        // Antes de "salario" ("13º salário" sem os números vira só "salario": ver DecimoTerceiro)
        new(["decimo terceiro", "gratificacao natalina"], CatalogoCategorias.DecimoTerceiro, null),
        new(["ferias", "abono de ferias"], CatalogoCategorias.Ferias, null),
        new(["fgts", "saque aniversario"], CatalogoCategorias.Fgts, null),
        new(["salario", "pro labore", "folha de pagamento"], "salario", null),
        new(["bolsa familia", "inss", "seguro desemprego", "auxilio brasil"], "beneficios", null),
    ];

    /// <summary>
    /// Estabelecimentos conhecidos, só para gastos. Os serviços online (iFood, Uber, streaming, lojas online) ficam em
    /// <see cref="Categorias.Servicos"/>, que vem antes.
    /// </summary>
    private static readonly RegraDeTermos[] Estabelecimentos =
    [
        new(["burger king", "mcdonalds", "mc donalds", "subway", "bobs",
             "habibs", "giraffas", "outback", "pizza", "pizzaria", "lanche", "lanches", "lanchonete", "restaurante", "bar", "boteco",
             "padaria", "confeitaria", "cafe", "cafeteria", "coffee", "sorveteria", "churrascaria", "hamburgueria"], null, CatalogoCategorias.Restaurantes),
        new(["farmacia", "farmacias", "drogaria", "drogarias", "drogasil", "droga raia", "panvel", "pague menos", "otica", "oticas",
             "otico", "clinica", "hospital", "laboratorio", "odonto", "odontologia", "dentista", "unimed", "fisioterapia"], null, "saude"),
        new(["posto", "auto posto", "combustivel", "combustiveis", "estacionamento", "pedagio", "sem parar", "conectcar", "veloe",
             "transportes passageiros", "trensurb", "bilhete unico"], null, "transporte"),
        new(["supermercado", "supermercados", "atacadao", "assai", "carrefour", "zaffari", "bistek", "angeloni", "giassi", "condor",
             "pao de acucar", "hortifruti", "acougue", "sacolao"], null, "mercado"),
        new(["cinema", "cinemas", "cinemark", "arcoplex", "teatro", "ingresso", "ingressos", "sympla", "eventim", "latam",
             "gol linhas", "azul linhas", "airbnb", "booking", "hotel", "hoteis", "pousada", "decolar"], null, "lazer"),
        new(["renner", "riachuelo", "zara", "centauro", "hering"], null, "vestuario"),
        new(["escola", "colegio", "faculdade", "universidade", "alura", "udemy", "coursera", "fiap"], null, "educacao"),
        new(["betano", "blaze", "sportingbet", "pixbet", "esportes da sorte", "estrela bet", "loteria", "loterias", "loterica"], null, "apostas"),
        new(["celesc", "copel", "cemig", "enel", "sabesp", "casan", "corsan", "sanepar", "comgas", "energia eletrica"], null, "contas"),
        new(["catarse"], null, "outros"),
    ];

    /// <summary>
    /// Como os bancos escrevem o pagamento da fatura na conta corrente (e o crédito dele no cartão), já normalizado:
    /// "Pagamento de fatura" (Nubank, Inter, C6), "PAGTO CARTAO CREDITO" (Bradesco, Santander), "PAG FAT CARTAO" (Caixa),
    /// "PGTO CARTAO DE CREDITO" (BB), "DEB AUTOM FATURA" (débito automático)... O "cartão" sozinho não basta:
    /// "pagamento cartão débito" é compra.
    /// </summary>
    private static string[] TermosDaFatura()
    {
        string[] pagar = ["pagamento", "pagto", "pgto", "pagt", "pag", "pg"];
        string[] debitoAutomatico = ["deb aut", "deb autom", "deb automatico", "debito aut", "debito autom", "debito automatico"];
        string[] ligacoes = ["", "de ", "da ", "do "];
        string[] faturaOuCredito = ["fatura", "fat", "cartao de credito", "cartao credito", "cartao de cred", "cartao cred"];

        var termos = pagar.Concat(debitoAutomatico)
            .SelectMany(p => ligacoes.SelectMany(l => faturaOuCredito.Select(f => $"{p} {l}{f}")))
            .Concat(debitoAutomatico.SelectMany(d => ligacoes.Select(l => $"{d} {l}cartao")))
            .Concat(["fatura cartao", "fatura de cartao", "fatura do cartao", "fat cartao",
                     "pagamento efetuado cartoes", "pagamento do cartao"]);
        return termos.Distinct().ToArray();
    }

    /// <summary>
    /// No cartão, crédito com "pagamento" é o pagamento da fatura ("Pagamento recebido", "PAGAMENTO EFETUADO", "PGTO DEBITO CONTA").
    /// Estorno e reembolso já foram reconhecidos antes, nas operações.
    /// </summary>
    private static readonly string[] PagamentoNoCartao = ["pagamento", "pagamentos", "pagto", "pgto"];

    public static string? Operacao(string chaveDescricao, Direcao direcao) =>
        BuscaDeTermos.Primeira(Operacoes, BuscaDeTermos.Preparar(chaveDescricao), direcao, BuscaDeTermos.Contem);

    /// <summary>O pagamento da fatura visto do cartão: um crédito dele com "pagamento" na descrição.</summary>
    public static string? PagamentoRecebidoNoCartao(string chaveDescricao, Direcao direcao, bool noCartao)
    {
        if (!noCartao || direcao != Direcao.Entrada) return null;
        var texto = BuscaDeTermos.Preparar(chaveDescricao);
        return PagamentoNoCartao.Any(p => BuscaDeTermos.Contem(texto, p)) ? CatalogoCategorias.FaturaCartao : null;
    }

    /// <summary>"13º salário", "13o sal", "13 salario": a chave perde os números, então olha a descrição original.</summary>
    public static string? DecimoTerceiro(string descricao, Direcao direcao) =>
        direcao == Direcao.Entrada && DecimoTerceiroRegex().IsMatch(descricao) ? CatalogoCategorias.DecimoTerceiro : null;

    [GeneratedRegex(@"\b13\s*[ºo°]?\s*sal", RegexOptions.IgnoreCase)]
    private static partial Regex DecimoTerceiroRegex();

    public static string? Estabelecimento(string chaveDescricao, Direcao direcao) =>
        BuscaDeTermos.Primeira(Estabelecimentos, BuscaDeTermos.Preparar(chaveDescricao), direcao, BuscaDeTermos.Contem);
}

/// <summary>
/// Toda transação passa por aqui, nesta ordem: regra do usuário → operação do banco pela descrição →
/// crédito de empréstimo → transferência entre contas próprias pelo agregador (a entrada, só com o par em outra conta conectada) →
/// Pix e TED (para qualquer pessoa ou empresa) →
/// serviço online conhecido (iFood, Uber, Netflix...) → categoria do agregador → estabelecimento pela descrição → compra genérica do agregador → pendente.
/// O objetivo é deixar para o usuário só o que ninguém além dele sabe.
/// </summary>
public static class Categorizador
{
    public static (string? CategoriaId, OrigemCategoria? Origem) Categorizar(
        Transacao t, IReadOnlyDictionary<(string Chave, Direcao Direcao), string> regrasDoUsuario,
        IReadOnlyCollection<ContratoDeEmprestimo>? emprestimos = null, IReadOnlyCollection<SaidaEntreContas>? saidasEntreContas = null)
    {
        // 1. O que o usuário pediu para lembrar vale mais que qualquer regra automática
        if (regrasDoUsuario.TryGetValue((t.ChaveDescricao, t.Direcao), out var daRegra))
            return (daRegra, OrigemCategoria.Regra);

        // 2 a 9. Regras automáticas, da mais confiável para a mais genérica
        var doAgregador = Combina(MapeamentoCategoriaAgregador.Mapear(t.CategoriaAgregador, t.Direcao));
        // Dinheiro de outra conta sua só "mudou de lugar" se a saída aparece em outra conta conectada. Sem o par, ele veio de fora
        // do PragFy (o salário que cai em outro banco e é repassado, por exemplo) e conta como entrada, pelo meio (Pix, TED)
        if (t.Direcao == Direcao.Entrada && doAgregador == CatalogoCategorias.EntreContas && saidasEntreContas?.Any(s => s.EhOParDe(t)) != true)
            doAgregador = null;
        var tipoDoAgregador = doAgregador is null ? (TipoMovimento?)null : CatalogoCategorias.Obter(doAgregador)?.Tipo;
        var automatica = Combina(RegrasDescricao.DecimoTerceiro(t.DescricaoDoBanco, t.Direcao))
                         ?? Combina(RegrasDescricao.Operacao(t.ChaveDescricao, t.Direcao))
                         ?? RegrasDescricao.PagamentoRecebidoNoCartao(t.ChaveDescricao, t.Direcao, t.NoCartao)
                         ?? (emprestimos?.Any(e => e.Reconhece(t)) == true ? CatalogoCategorias.EmprestimoRecebido : null)
                         // Para a própria conta em outro banco, pagamento da fatura, aplicação: o dinheiro só mudou de lugar
                         ?? (tipoDoAgregador == TipoMovimento.Transferencia ? doAgregador : null)
                         // Entrada que o banco diz ser salário, benefício ou rendimento é renda, mesmo vindo por Pix
                         ?? (t.Direcao == Direcao.Entrada && tipoDoAgregador == TipoMovimento.Receita ? doAgregador : null)
                         // O nome do serviço vale mais que o meio e que a categoria do agregador: um Pix para a Uber é corrida,
                         // e "Amazon Music" vem como "Digital services"
                         ?? (t.Direcao == Direcao.Saida ? Servicos.Reconhecer(t.DescricaoDoBanco)?.CategoriaId : null)
                         ?? Combina(TransferenciaEntrePessoas.Categoria(t.Meio, t.Direcao))
                         ?? doAgregador
                         ?? Combina(RegrasDescricao.Estabelecimento(t.ChaveDescricao, t.Direcao))
                         ?? Combina(MapeamentoCategoriaAgregador.MapearGenerica(t.CategoriaAgregador, t.Direcao));
        if (automatica is not null)
            return (automatica, OrigemCategoria.Agregador);

        // 10. Pendente: o usuário classifica em "A classificar"
        return (null, null);

        string? Combina(string? categoriaId) => categoriaId is not null && CategoriaCombina(categoriaId, t.Direcao) ? categoriaId : null;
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

/// <summary>
/// Saída de uma conta conectada para outra conta da mesma pessoa. É o par de uma entrada "entre suas contas" em outra conta
/// conectada, no mesmo valor e em até <see cref="DiasDeTolerancia"/> dias: aí o dinheiro só mudou de lugar e não conta duas vezes.
/// </summary>
public sealed record SaidaEntreContas(Guid ContaId, DateOnly Data, decimal Valor)
{
    public const int DiasDeTolerancia = 3;

    public static SaidaEntreContas De(Transacao t) => new(t.ContaId, t.Data, t.Valor);

    public bool EhOParDe(Transacao entrada) =>
        entrada.ContaId != ContaId && entrada.Valor == Valor && Math.Abs(entrada.Data.DayNumber - Data.DayNumber) <= DiasDeTolerancia;
}
