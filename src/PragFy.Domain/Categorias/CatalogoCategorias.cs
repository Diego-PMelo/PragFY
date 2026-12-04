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
    public const string Transacoes = "transacoes";
    public const string Servicos = "servicos";

    public static IReadOnlyList<Grupo> Grupos { get; } =
    [
        G(Essencial,     "Essencial",            "#3355ff", "Não cortamos o essencial.", 1),
        G(Ajustavel,     "Dá para ajustar",      "#f59e0b", "Onde costuma estar a economia.", 2),
        G(CustoDinheiro, "Custo do dinheiro",    "#e05252", "Juros e tarifas: dinheiro que não volta.", 3),
        G(Risco,         "Risco",                "#db2777", "Gastos que podem virar um problema.", 4),
        G(Divida,        "Pagamento de dívidas", "#8b5cf6", "Parcelas e pagamentos de dívidas.", 5),
        G(Transacoes,    "Transações",           "#0d9488", "Pix e TED, para pessoas e empresas.", 6),
        G(Servicos,      "Serviços",             "#0891b2", "Apps e serviços online: delivery, transporte, streaming, compras.", 7),
    ];

    public static IReadOnlyList<Categoria> Categorias { get; } =
    [
        // Receitas
        R("salario",     "Salário",               "#1a9e5c", "bi-briefcase", 1),
        R("bicos",       "Bicos e extras",        "#8b5cf6", "bi-stars", 2),
        R("vendas",      "Vendas",                "#0891b2", "bi-basket", 3),
        R("beneficios",  "Benefícios do governo", "#16a34a", "bi-bank2", 4),
        R("rendimentos", "Rendimentos",           "#3355ff", "bi-graph-up", 5),
        R(PixEntrada,    "Transações (PIX)",      "#0d9488", "bi-qr-code", 5),
        R(TedEntrada,    "Transações (TED)",      "#0f766e", "bi-send", 6),
        R("outrasrec",   "Outras entradas",       "#64748b", "bi-plus-circle", 7),
        // Renda extra: só uma ou duas vezes por ano, fica fora do mês típico do plano
        RendaExtra(Ferias,         "Férias",       "#16a34a", "bi-sun", 8),
        RendaExtra(DecimoTerceiro, "13º salário",  "#15803d", "bi-gift", 9),
        RendaExtra(Fgts,           "Saque-aniversário (FGTS)", "#0f766e", "bi-piggy-bank", 10),
        // O dinheiro do empréstimo entrou na conta, mas não se repete: o plano não conta como renda. O saldo dele está nas dívidas.
        new() { Id = EmprestimoRecebido, Nome = "Empréstimo", Tipo = TipoMovimento.Receita, Cor = "#64748b", Icone = "bi-cash-coin", Ordem = 11, ForaDoPlano = true },

        // Despesas
        D("moradia",     "Moradia",             Essencial,     "#e55353", "bi-house", 10),
        D("contas",      "Contas da casa",      Essencial,     "#6366f1", "bi-lightning", 11),
        D("mercado",     "Mercado",             Essencial,     "#f59e0b", "bi-cart", 12),
        D("transporte",  "Transporte",          Essencial,     "#0891b2", "bi-bus-front", 13),
        D("saude",       "Saúde",               Essencial,     "#db2777", "bi-heart-pulse", 14),
        D("celular",     "Celular e internet",  Essencial,     "#0ea5e9", "bi-phone", 15),
        D("educacao",    "Educação",            Essencial,     "#14b8a6", "bi-mortarboard", 16),
        // Bar, restaurante, padaria e pizzaria pagos na hora. O delivery por app está em Serviços.
        D(Restaurantes,  "Restaurantes e lanches", Ajustavel,  "#fb923c", "bi-cup-hot", 20),
        D("lazer",       "Lazer",               Ajustavel,     "#65a30d", "bi-controller", 23),
        D("vestuario",   "Vestuário",           Ajustavel,     "#c084fc", "bi-bag-heart", 24),
        D("outros",      "Outros gastos",       Ajustavel,     "#94a3b8", "bi-three-dots", 27),
        D("juros",       "Juros e encargos",    CustoDinheiro, "#ef4444", "bi-percent", 30),
        D("tarifas",     "Tarifas bancárias",   CustoDinheiro, "#f87171", "bi-bank", 31),
        D("apostas",     "Apostas",             Risco,         "#be185d", "bi-dice-5", 40),
        // Serviços online conhecidos (Servicos.cs reconhece cada um pelo nome). No extrato, as compras do mesmo serviço se juntam.
        D(DeliveryApp,   "Delivery",            Servicos,      "#f97316", "bi-bicycle", 41),
        D(TransporteApp, "Transporte por app",  Servicos,      "#38bdf8", "bi-car-front", 42),
        D(Streaming,     "Streaming",           Servicos,      "#e11d48", "bi-tv", 43),
        D(AppsEJogos,    "Apps e jogos",        Servicos,      "#a78bfa", "bi-grid", 44),
        D(ComprasOnline, "Compras online",      Servicos,      "#eab308", "bi-box-seam", 45),
        D("parcelas",    "Parcelas de dívidas", Divida,        "#7c3aed", "bi-credit-card", 50),
        // Todo Pix e toda TED, para pessoa ou empresa. Os da mesma pessoa se juntam no extrato.
        D(PixSaida,      "Transações (PIX)",    Transacoes,    "#0d9488", "bi-qr-code", 55),
        D(TedSaida,      "Transações (TED)",    Transacoes,    "#0f766e", "bi-send", 56),

        // Transferências: não são receita nem despesa
        T(EntreContas,    "Entre suas contas",          "#64748b", "bi-arrow-left-right", 60),
        T(FaturaCartao,   "Pagamento da fatura",        "#64748b", "bi-credit-card-2-back", 61),
        // Caixinha e aplicação continuam sendo dinheiro do usuário: guardar não é gastar
        T(Investimentos,  "Investimentos e caixinhas",  "#64748b", "bi-safe", 62),
    ];

    public const string EntreContas = "entre-contas";
    public const string FaturaCartao = "fatura-cartao";
    public const string Investimentos = "investimentos";
    public const string EmprestimoRecebido = "emprestimo-recebido";
    public const string PixSaida = "pix-saida";
    public const string PixEntrada = "pix-entrada";
    public const string TedSaida = "ted-saida";
    public const string TedEntrada = "ted-entrada";
    public const string Ferias = "ferias";
    public const string DecimoTerceiro = "decimo-terceiro";
    public const string Fgts = "fgts";
    public const string Restaurantes = "delivery";
    public const string DeliveryApp = "delivery-app";
    public const string TransporteApp = "apps";
    public const string Streaming = "streaming";
    public const string AppsEJogos = "assinaturas";
    public const string ComprasOnline = "compras-online";

    /// <summary>A categoria do catálogo ou, para um id <c>u.</c>, a criada pelo usuário (com o grupo e o tipo tirados do id).</summary>
    public static Categoria? Obter(string id) => Categorias.FirstOrDefault(c => c.Id == id) ?? CategoriaDoUsuario.DoId(id);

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
