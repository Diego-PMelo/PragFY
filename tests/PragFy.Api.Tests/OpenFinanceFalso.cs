using System.Collections.Concurrent;
using PragFy.Domain.OpenFinance;

namespace PragFy.Api.Tests;

/// <summary>Cenário de um item: o que o agregador devolveria para ele.</summary>
internal sealed class CenarioItem
{
    public required ItemExterno Item { get; set; }
    public List<ContaExterna> Contas { get; } = [];
    public Dictionary<string, List<TransacaoExterna>> Transacoes { get; } = [];
    public Dictionary<string, List<FaturaExterna>> Faturas { get; } = [];
    public List<EmprestimoExterno> Emprestimos { get; } = [];
    public List<InvestimentoExterno> Investimentos { get; } = [];
}

/// <summary>Open Finance de mentira para os testes: nenhum teste chama a Pluggy de verdade.</summary>
internal sealed class OpenFinanceFalso : IOpenFinanceProvider
{
    public ConcurrentDictionary<string, CenarioItem> Itens { get; } = new();
    public bool Configurado { get; set; } = true;

    public Task<bool> ConfiguradoAsync(CancellationToken ct) => Task.FromResult(Configurado);

    /// <summary>A Pluggy de mentira recusa o secret "recusado".</summary>
    public Task<bool> CredenciaisValidasAsync(string clientId, string clientSecret, CancellationToken ct) =>
        Task.FromResult(clientSecret != "recusado");

    public Task<string> CriarTokenDeConexaoAsync(string usuarioId, CancellationToken ct) =>
        Configurado ? Task.FromResult($"token-de:{usuarioId}") : throw new OpenFinanceIndisponivelException("Sem credenciais.");

    public Task<ItemExterno?> ObterItemAsync(string itemId, CancellationToken ct) =>
        Task.FromResult(Itens.TryGetValue(itemId, out var c) ? c.Item : null);

    public Task<IReadOnlyList<ContaExterna>> ListarContasAsync(string itemId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ContaExterna>>(Itens[itemId].Contas.ToList());

    public Task<IReadOnlyList<TransacaoExterna>> ListarTransacoesAsync(string contaId, DateOnly desde, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TransacaoExterna>>(Itens.Values
            .SelectMany(c => c.Transacoes.TryGetValue(contaId, out var l) ? l : [])
            .Where(t => t.Data >= desde).ToList());

    public Task<IReadOnlyList<FaturaExterna>> ListarFaturasAsync(string contaId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<FaturaExterna>>(Itens.Values.SelectMany(c => c.Faturas.TryGetValue(contaId, out var l) ? l : []).ToList());

    /// <summary>Simula um banco que não libera investimentos para as credenciais.</summary>
    public bool InvestimentosRecusados { get; set; }

    public Task<IReadOnlyList<InvestimentoExterno>> ListarInvestimentosAsync(string itemId, CancellationToken ct) =>
        InvestimentosRecusados
            ? throw new OpenFinanceIndisponivelException("A Pluggy recusou o acesso a /investments (403).")
            : Task.FromResult<IReadOnlyList<InvestimentoExterno>>(Itens[itemId].Investimentos.ToList());

    public Task<IReadOnlyList<EmprestimoExterno>> ListarEmprestimosAsync(string itemId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<EmprestimoExterno>>(Itens[itemId].Emprestimos.ToList());

    /// <summary>
    /// Cenário parecido com o da Maria do protótipo: salário, bicos por Pix, mercado, aposta,
    /// pagamento da fatura, cheque especial em uso, cartão no rotativo e um crediário.
    /// Todas as transações caem em <paramref name="dia"/>.
    /// </summary>
    public CenarioItem CenarioMaria(string itemId, DateOnly dia)
    {
        var p = itemId[..8];
        var corrente = new ContaExterna($"{p}-corrente", TipoConta.Corrente, "Conta corrente", "1234-5", -480m, null, 480m, null);
        var cartao = new ContaExterna($"{p}-cartao", TipoConta.Cartao, "Cartão Visa", "4321", 3200m, 3500m, null, 200m);

        TransacaoExterna T(string id, string descricao, decimal valor, Direcao d, string? categoria) =>
            new($"{p}-{id}", dia, descricao, descricao.ToUpperInvariant(), valor, d, categoria, null, true);

        var cenario = new CenarioItem { Item = new ItemExterno(itemId, "Banco Horizonte", "#ea580c", "UPDATED", "SUCCESS", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMonths(11)) };
        cenario.Contas.AddRange([corrente, cartao]);
        cenario.Transacoes[corrente.Id] =
        [
            T("t1", "Salário novembro", 1850m, Direcao.Entrada, "Salary"),
            T("t2", "Depósito J Silva 14/11", 250m, Direcao.Entrada, "Transfers"),
            T("t3", "Depósito J Silva 02/11", 250m, Direcao.Entrada, "Transfers"),
            T("t4", "Atacarejo", 260m, Direcao.Saida, "Groceries"),
            T("t5", "Site de apostas", 80m, Direcao.Saida, "Gambling"),
            T("t6", "Pagamento fatura cartão", 900m, Direcao.Saida, "Credit card payment"),
        ];
        cenario.Transacoes[cartao.Id] =
        [
            T("k1", "Lanche delivery iFood", 62m, Direcao.Saida, "Food delivery"),
            T("k2", "Compra deb 2211 Loja 04", 89m, Direcao.Saida, "Shopping"),
        ];
        cenario.Faturas[cartao.Id] = [new($"{p}-f1", dia.AddDays(-20), 3100m, 200m, 416m)];
        cenario.Emprestimos.Add(new($"{p}-l1", "Crediário Geladeira", "FINANCING", 1080m, 0.035m, 6));

        Itens[itemId] = cenario;
        return cenario;
    }
}
