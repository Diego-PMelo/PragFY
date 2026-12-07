using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Options;
using PragFy.Domain.OpenFinance;

namespace PragFy.Infrastructure.OpenFinance.Belvo;

/// <summary>
/// Open Finance da edição Comercial (docs/decisoes.md #10a): lê da Belvo os links criados pelo widget dentro do app.
/// Traduz tudo para o vocabulário que o domínio já usa (o mesmo da Pluggy): categorias, tipos de empréstimo e de
/// investimento e status. Assim nenhuma regra de dinheiro conhece a Belvo.
/// </summary>
public sealed class BelvoProvider(ClienteBelvo belvo, IOptions<OpcoesBelvo> opcoes) : IOpenFinanceProvider
{
    // Uma sincronização pede as contas, depois as transações e as faturas de cada uma: guarda o que já veio neste escopo
    private readonly Dictionary<string, List<BelvoConta>> _contasPorLink = [];
    private readonly Dictionary<string, string> _linkDaConta = [];
    private readonly Dictionary<string, List<BelvoFatura>> _faturasPorLink = [];

    // Nome e cor dos bancos mudam pouco: valem para a vida do processo
    private static readonly ConcurrentDictionary<string, BelvoInstituicao?> Instituicoes = new();

    public Task<bool> ConfiguradoAsync(CancellationToken ct) => Task.FromResult(opcoes.Value.Configurado);

    public async Task<ItemExterno?> ObterItemAsync(string itemId, CancellationToken ct)
    {
        var link = await belvo.GetAsync<BelvoLink>($"/api/links/{Uri.EscapeDataString(itemId)}/", ct, nuloSe404: true);
        if (link is null) return null;
        var instituicao = await InstituicaoAsync(link.Institution, ct);
        return new ItemExterno(
            link.Id,
            instituicao?.DisplayName ?? link.Institution,
            instituicao?.PrimaryColor,
            StatusDoLink(link.Status),
            StatusExecucao: link.Status,
            AtualizadoNoBancoEm: link.LastAccessedAt,
            AutorizacaoExpiraEm: null);
    }

    public Task RemoverItemAsync(string itemId, CancellationToken ct) => belvo.ApagarLinkAsync(itemId, ct);

    /// <summary>O link como a Belvo guarda, com o <c>external_id</c> do dono. Nulo se não existir.</summary>
    public Task<BelvoLink?> LinkAsync(string linkId, CancellationToken ct) =>
        belvo.GetAsync<BelvoLink>($"/api/links/{Uri.EscapeDataString(linkId)}/", ct, nuloSe404: true);

    /// <summary>Os links que a Belvo tem para um usuário do PragFy (o <c>external_id</c> do widget).</summary>
    public Task<List<BelvoLink>> LinksDoUsuarioAsync(string externalId, CancellationToken ct) =>
        belvo.ListarAsync<BelvoLink>($"/api/links/?external_id={Uri.EscapeDataString(externalId)}", ct);

    public async Task<IReadOnlyList<ContaExterna>> ListarContasAsync(string itemId, CancellationToken ct) =>
        (await ContasAsync(itemId, ct))
            .Select(ConverterConta)
            .OfType<ContaExterna>()
            .ToList();

    public async Task<IReadOnlyList<TransacaoExterna>> ListarTransacoesAsync(string contaId, DateOnly desde, CancellationToken ct)
    {
        var link = await LinkDaContaAsync(contaId, ct);
        var transacoes = await belvo.ListarAsync<BelvoTransacao>(
            $"/api/transactions/?link={Uri.EscapeDataString(link)}&account={Uri.EscapeDataString(contaId)}&value_date__gte={desde:yyyy-MM-dd}", ct);
        return transacoes
            .Where(t => t.Account is null || t.Account.Id == contaId)
            .Select(Converter)
            .ToList();
    }

    public async Task<IReadOnlyList<FaturaExterna>> ListarFaturasAsync(string contaId, CancellationToken ct)
    {
        var link = await LinkDaContaAsync(contaId, ct);
        if (!_faturasPorLink.TryGetValue(link, out var faturas))
            _faturasPorLink[link] = faturas = await belvo.ListarAsync<BelvoFatura>($"/api/bills/?link={Uri.EscapeDataString(link)}", ct);

        return faturas
            .Where(f => f.Account?.Id == contaId && Data(f.DueDate) is not null)
            .Select(f => new FaturaExterna(
                f.Id,
                Data(f.DueDate)!.Value,
                f.TotalAmount ?? 0,
                f.MinimumAmount,
                (f.FinanceCharges ?? []).Where(c => c.Type is "LATE_PAYMENT_INTEREST" or "LATE_FEE" or "ARREARS_INTEREST").Sum(c => c.Amount ?? 0)))
            .ToList();
    }

    public async Task<IReadOnlyList<InvestimentoExterno>> ListarInvestimentosAsync(string itemId, CancellationToken ct)
    {
        var investimentos = await belvo.ListarAsync<BelvoInvestimento>($"/api/br/investments/?link={Uri.EscapeDataString(itemId)}", ct);
        return investimentos.Select(i =>
        {
            var (tipo, subtipo) = TipoDoInvestimento(i.Type, i.ProductName);
            var saldo = i.Balance?.NetValue ?? i.Balance?.GrossValue ?? 0;
            return new InvestimentoExterno(i.Id, string.IsNullOrWhiteSpace(i.ProductName) ? "Aplicação" : i.ProductName!, tipo, subtipo, saldo, saldo > 0);
        }).ToList();
    }

    /// <summary>Na Belvo, empréstimos e financiamentos são contas com <c>loan_data</c>.</summary>
    public async Task<IReadOnlyList<EmprestimoExterno>> ListarEmprestimosAsync(string itemId, CancellationToken ct) =>
        (await ContasAsync(itemId, ct))
            .Where(c => TipoDoEmprestimo(c.Category) is not null)
            .Select(c => new EmprestimoExterno(
                c.Id,
                string.IsNullOrWhiteSpace(c.Name) ? "Empréstimo" : c.Name!,
                TipoDoEmprestimo(c.Category)!,
                c.LoanData?.OutstandingBalance ?? c.Balance?.Current,
                TaxaMensal(c.LoanData?.InterestRates),
                c.LoanData?.NumberOfInstallmentsOutstanding,
                Data(c.LoanData?.ContractStartDate),
                c.LoanData?.ContractAmount,
                c.LoanData?.NumberOfInstallmentsTotal,
                c.LoanData?.NumberOfInstallmentsPaid))
            .ToList();

    internal static ContaExterna? ConverterConta(BelvoConta c)
    {
        TipoConta? tipo = c.Category switch
        {
            "CHECKING_ACCOUNT" => TipoConta.Corrente,
            "SAVINGS_ACCOUNT" => TipoConta.Poupanca,
            "CREDIT_CARD" => TipoConta.Cartao,
            _ => null,   // contratos de crédito viram empréstimos; contas de investimento, investimentos
        };
        if (tipo is null) return null;
        return new ContaExterna(
            c.Id,
            tipo.Value,
            string.IsNullOrWhiteSpace(c.Name) ? NomePadrao(tipo.Value) : c.Name!,
            c.Number,
            c.Balance?.Current ?? 0,
            c.CreditData?.CreditLimit,
            c.Overdraft?.Used is > 0 ? c.Overdraft.Used : null,
            c.CreditData?.MinimumPayment);
    }

    internal static TransacaoExterna Converter(BelvoTransacao t)
    {
        var direcao = t.Type == "INFLOW" ? Direcao.Entrada : Direcao.Saida;
        var descricao = string.IsNullOrWhiteSpace(t.Description) ? t.Merchant?.MerchantName ?? "Sem descrição" : t.Description!.Trim();
        return new TransacaoExterna(
            t.Id,
            Data(t.ValueDate) ?? throw new FormatException($"Data inválida na transação {t.Id}: {t.ValueDate}"),
            descricao,
            t.Description,
            Math.Abs(t.Amount),
            direcao,
            Categoria(t.Category, t.Subcategory),
            CategoriaAgregadorId: null,
            Confirmada: t.Status != "PENDING",
            MeioDePagamento: Meio(t.OperationType),
            Contraparte: null);   // a Belvo não manda o nome de quem está do outro lado; o domínio tira da descrição
    }

    /// <summary>
    /// A subcategoria da Belvo é mais precisa que a categoria ("Gas" dentro de "Transport & Travel"). As que o domínio
    /// entenderia errado viram o nome equivalente do vocabulário dele.
    /// </summary>
    internal static string? Categoria(string? categoria, string? subcategoria)
    {
        var sub = subcategoria?.Trim();
        if (!string.IsNullOrEmpty(sub) && sub != "Other")
            return Equivalentes.TryGetValue(sub, out var equivalente) ? equivalente : sub;
        var cat = categoria?.Trim();
        if (string.IsNullOrEmpty(cat) || cat == "Unknown") return null;
        return Equivalentes.TryGetValue(cat, out var daCategoria) ? daCategoria : cat;
    }

    private static readonly Dictionary<string, string> Equivalentes = new(StringComparer.OrdinalIgnoreCase)
    {
        // Subcategorias
        ["Gas"] = "Gas station",
        ["Credit Card"] = "Credit card payment",
        ["Instalment"] = "Loan",
        ["Personal"] = "Loan",
        ["Auto"] = "Loan",
        ["Mortgage"] = "Loan",
        ["Pay Advance"] = "Loan",
        ["Interest & Charges"] = "Interests charged",
        ["Electricity & Energy"] = "Electricity",
        ["Delivery"] = "Food delivery",
        ["Taxis & Rideshares"] = "Taxi",
        ["Public Transit"] = "Public transportation",
        ["Parking & Tolls"] = "Parking",
        ["Movie & Audio"] = "Streaming",
        ["Apps, Software and Cloud Services"] = "Digital services",
        ["E-commerce"] = "Online shopping",
        ["Lottery"] = "Gambling",
        ["Savings"] = "Investment",
        ["Fixed income"] = "Investment",
        ["Equity"] = "Investment",
        ["Investment Funds"] = "Investment",
        ["Interest"] = "Interest received",
        ["Government"] = "Government aid",
        ["Chargeback"] = "Refund",
        ["Clothing & Accessories"] = "Clothing",
        ["Pharmacies"] = "Pharmacy",
        ["Flights"] = "Airline",
        ["Auto Rental"] = "Travel",
        ["Bakery & Coffee"] = "Eating out",
        ["Bars & Nightclubs"] = "Eating out",
        ["Convenience Store"] = "Groceries",
        // Categorias (quando não há subcategoria)
        ["Bills & Utilities"] = "Utilities",
        ["Credits & Loans"] = "Loan",
        ["Fees & Charges"] = "Bank fees",
        ["Investments & Savings"] = "Investment",
        ["Personal Shopping"] = "Shopping",
        ["Online Platforms & Leisure"] = "Entertainment",
    };

    /// <summary>Meio de pagamento no vocabulário do domínio: PIX; TED, DOC e transferência no mesmo banco viram TED; cartão na conta é débito.</summary>
    internal static string? Meio(string? operacao) => operacao?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "PIX" => TransferenciaEntrePessoas.Pix,
        "TED" or "DOC" or "TEF" or "TRANSFERENCIA_MESMA_INSTITUICAO" => TransferenciaEntrePessoas.Ted,
        "CARTAO" => TransferenciaEntrePessoas.Debito,
        var outro => outro.Length > 20 ? outro[..20] : outro,
    };

    /// <summary>valid: atualizado; invalid e token_required: o usuário precisa reconectar.</summary>
    internal static string StatusDoLink(string? status) => status switch
    {
        "valid" => "UPDATED",
        "invalid" or "token_required" => "LOGIN_ERROR",
        _ => "UPDATING",
    };

    /// <summary>O tipo de empréstimo que o domínio espera (o "kind" da Pluggy), ou nulo se a conta não é um contrato de crédito.</summary>
    internal static string? TipoDoEmprestimo(string? categoria) => categoria switch
    {
        "LOAN_ACCOUNT" => "LOAN",
        "FINANCING_ACCOUNT" => "FINANCING",
        "INVOICE_FINANCING_ACCOUNT" => "INVOICE_FINANCING",
        "ADVANCE_DEPOSIT_ACCOUNT" => "UNARRANGED_ACCOUNT_OVERDRAFT",
        _ => null,
    };

    /// <summary>Tipo e subtipo como o domínio espera: renda fixa é FIXED_INCOME, com o produto (CDB, RDB, DEBENTURES...) no subtipo.</summary>
    internal static (string Tipo, string? Subtipo) TipoDoInvestimento(string? tipo, string? produto) => tipo switch
    {
        "FIXED_INCOME_BANKING" or "FIXED_INCOME_CREDIT" => ("FIXED_INCOME", produto?.Trim().ToUpperInvariant()),
        "TREASURY_BOND" => ("FIXED_INCOME", "TREASURY"),
        "INVESTMENT_FUND" => ("MUTUAL_FUND", null),
        "VARIABLE_INCOME" => ("EQUITY", null),
        _ => (tipo ?? "OTHER", null),
    };

    /// <summary>Taxa pré-fixada do contrato, convertida para mensal (a Belvo usa decimal: 0,062 é 6,2%).</summary>
    internal static decimal? TaxaMensal(IEnumerable<BelvoTaxaDeJuros>? taxas)
    {
        var taxa = taxas?.Select(t => t.InterestRateData).FirstOrDefault(d => d?.PreFixedRate is > 0);
        if (taxa?.PreFixedRate is not { } valor) return null;
        return taxa.Type == "MONTHLY" ? valor : IdentificacaoDividas.AnualParaMensal(valor);
    }

    private static DateOnly? Data(string? texto) =>
        !string.IsNullOrWhiteSpace(texto) && DateOnly.TryParseExact(texto.Length >= 10 ? texto[..10] : texto, "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;

    private static string NomePadrao(TipoConta tipo) => tipo switch
    {
        TipoConta.Cartao => "Cartão de crédito",
        TipoConta.Poupanca => "Poupança",
        _ => "Conta corrente",
    };

    private async Task<List<BelvoConta>> ContasAsync(string linkId, CancellationToken ct)
    {
        if (_contasPorLink.TryGetValue(linkId, out var contas)) return contas;
        contas = await belvo.ListarAsync<BelvoConta>($"/api/accounts/?link={Uri.EscapeDataString(linkId)}", ct);
        foreach (var c in contas) _linkDaConta[c.Id] = linkId;
        return _contasPorLink[linkId] = contas;
    }

    private async Task<string> LinkDaContaAsync(string contaId, CancellationToken ct)
    {
        if (_linkDaConta.TryGetValue(contaId, out var link)) return link;
        var conta = await belvo.GetAsync<BelvoConta>($"/api/accounts/{Uri.EscapeDataString(contaId)}/", ct)
                    ?? throw new OpenFinanceIndisponivelException($"A Belvo não encontrou a conta {contaId}.");
        return _linkDaConta[contaId] = conta.Link ?? throw new OpenFinanceIndisponivelException($"A conta {contaId} veio sem link da Belvo.");
    }

    private async Task<BelvoInstituicao?> InstituicaoAsync(string nome, CancellationToken ct)
    {
        if (Instituicoes.TryGetValue(nome, out var conhecida)) return conhecida;
        try
        {
            var lista = await belvo.GetAsync<BelvoPagina<BelvoInstituicao>>($"/api/institutions/?name={Uri.EscapeDataString(nome)}", ct);
            return Instituicoes[nome] = lista?.Results?.FirstOrDefault();
        }
        catch (HttpRequestException)
        {
            return null;   // sem o nome bonito, vale o código da instituição
        }
    }
}
