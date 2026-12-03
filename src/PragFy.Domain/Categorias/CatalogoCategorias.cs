namespace PragFy.Domain.Categorias;

/// <summary>
/// Catálogo inicial de grupos e categorias, vindo do protótipo (prototipo/js/data.js).
/// É a fonte do seed do banco: mudar aqui gera uma nova migration.
/// </summary>
public static class CatalogoCategorias
{
    public const string Essencial = "essencial";
    public const string Ajustavel = "ajustavel";
    public const string CustoDinheiro = "custo-dinheiro";
    public const string Risco = "risco";
    public const string Divida = "divida";

    public static IReadOnlyList<Grupo> Grupos { get; } =
    [
        G(Essencial,     "Essencial",            "#3355ff", "Não cortamos o essencial.", 1),
        G(Ajustavel,     "Dá para ajustar",      "#f59e0b", "Onde costuma estar a economia.", 2),
        G(CustoDinheiro, "Custo do dinheiro",    "#e05252", "Juros e tarifas: dinheiro que não volta.", 3),
        G(Risco,         "Risco",                "#db2777", "Gastos que podem virar um problema.", 4),
        G(Divida,        "Pagamento de dívidas", "#8b5cf6", "Parcelas e pagamentos de dívidas.", 5),
    ];

    public static IReadOnlyList<Categoria> Categorias { get; } =
    [
        // Receitas
        R("salario",     "Salário",               "#1a9e5c", "bi-briefcase", 1),
        R("bicos",       "Bicos e extras",        "#8b5cf6", "bi-stars", 2),
        R("vendas",      "Vendas",                "#0891b2", "bi-basket", 3),
        R("beneficios",  "Benefícios do governo", "#16a34a", "bi-bank2", 4),
        R("rendimentos", "Rendimentos",           "#3355ff", "bi-graph-up", 5),
        R(DePessoas,     "Transferências de pessoas", "#0d9488", "bi-people", 6),
        R("outrasrec",   "Outras entradas",       "#64748b", "bi-plus-circle", 7),
        // Renda extra: só uma ou duas vezes por ano, fica fora do mês típico do plano
        RendaExtra(FeriasE13, "Férias e 13º",       "#16a34a", "bi-sun", 8),
        RendaExtra(Fgts,      "FGTS",               "#0f766e", "bi-piggy-bank", 9),

        // Despesas
        D("moradia",     "Moradia",             Essencial,     "#e55353", "bi-house", 10),
        D("contas",      "Contas da casa",      Essencial,     "#6366f1", "bi-lightning", 11),
        D("mercado",     "Mercado",             Essencial,     "#f59e0b", "bi-cart", 12),
        D("transporte",  "Transporte",          Essencial,     "#0891b2", "bi-bus-front", 13),
        D("saude",       "Saúde",               Essencial,     "#db2777", "bi-heart-pulse", 14),
        D("celular",     "Celular e internet",  Essencial,     "#0ea5e9", "bi-phone", 15),
        D("educacao",    "Educação",            Essencial,     "#14b8a6", "bi-mortarboard", 16),
        D("delivery",    "Delivery e lanches",  Ajustavel,     "#fb923c", "bi-bag", 20),
        D("apps",        "Apps de transporte",  Ajustavel,     "#38bdf8", "bi-car-front", 21),
        D("assinaturas", "Assinaturas",         Ajustavel,     "#a78bfa", "bi-play-btn", 22),
        D("lazer",       "Lazer",               Ajustavel,     "#65a30d", "bi-controller", 23),
        D("vestuario",   "Vestuário",           Ajustavel,     "#c084fc", "bi-bag-heart", 24),
        D(ParaPessoas,   "Transferências para pessoas", Ajustavel, "#0d9488", "bi-people", 26),
        D("outros",      "Outros gastos",       Ajustavel,     "#94a3b8", "bi-three-dots", 27),
        D("juros",       "Juros e encargos",    CustoDinheiro, "#ef4444", "bi-percent", 30),
        D("tarifas",     "Tarifas bancárias",   CustoDinheiro, "#f87171", "bi-bank", 31),
        D("apostas",     "Apostas",             Risco,         "#be185d", "bi-dice-5", 40),
        D("parcelas",    "Parcelas de dívidas", Divida,        "#7c3aed", "bi-credit-card", 50),

        // Transferências: não são receita nem despesa
        T(EntreContas,    "Entre suas contas",          "#64748b", "bi-arrow-left-right", 60),
        T(FaturaCartao,   "Pagamento da fatura",        "#64748b", "bi-credit-card-2-back", 61),
        // Caixinha e aplicação continuam sendo dinheiro do usuário: guardar não é gastar
        T(Investimentos,  "Investimentos e caixinhas",  "#64748b", "bi-safe", 62),
        // O dinheiro do empréstimo não é renda: o que conta é cada parcela paga, no mês em que sai
        T(EmprestimoRecebido, "Empréstimo recebido",    "#64748b", "bi-cash-coin", 63),
    ];

    public const string EntreContas = "entre-contas";
    public const string FaturaCartao = "fatura-cartao";
    public const string Investimentos = "investimentos";
    public const string EmprestimoRecebido = "emprestimo-recebido";
    public const string ParaPessoas = "para-pessoas";
    public const string DePessoas = "de-pessoas";
    public const string FeriasE13 = "ferias-13";
    public const string Fgts = "fgts";

    public static Categoria? Obter(string id) => Categorias.FirstOrDefault(c => c.Id == id);

    private static Categoria T(string id, string nome, string cor, string icone, int ordem) =>
        new() { Id = id, Nome = nome, Tipo = TipoMovimento.Transferencia, Cor = cor, Icone = icone, Ordem = ordem };

    private static Grupo G(string id, string nome, string cor, string descricao, int ordem) =>
        new() { Id = id, Nome = nome, Cor = cor, Descricao = descricao, Ordem = ordem };

    private static Categoria R(string id, string nome, string cor, string icone, int ordem) =>
        new() { Id = id, Nome = nome, Tipo = TipoMovimento.Receita, Cor = cor, Icone = icone, Ordem = ordem };

    private static Categoria RendaExtra(string id, string nome, string cor, string icone, int ordem) =>
        new() { Id = id, Nome = nome, Tipo = TipoMovimento.Receita, Cor = cor, Icone = icone, Ordem = ordem, Extra = true };

    private static Categoria D(string id, string nome, string grupoId, string cor, string icone, int ordem) =>
        new() { Id = id, Nome = nome, Tipo = TipoMovimento.Despesa, GrupoId = grupoId, Cor = cor, Icone = icone, Ordem = ordem };
}
