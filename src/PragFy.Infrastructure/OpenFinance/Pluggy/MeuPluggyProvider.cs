using PragFy.Domain;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Protecao;

namespace PragFy.Infrastructure.OpenFinance.Pluggy;

/// <summary>
/// Open Finance da edição Pessoal: lê, com as credenciais do Meu Pluggy da própria conta, os items que ela
/// conectou lá (docs/decisoes.md #4 e #10). A API não lista esses items; os itemId são cadastrados no PragFy.
/// </summary>
public sealed class MeuPluggyProvider(ClientePluggy pluggy, IFonteDeCredenciaisPluggy fonte) : IOpenFinanceProvider
{
    private const int TamanhoPagina = 500;
    private CredenciaisPluggy? _credenciais;

    public async Task<bool> ConfiguradoAsync(CancellationToken ct)
    {
        try
        {
            return await fonte.ResolverAsync(ct) is not null;
        }
        catch (SegredoIndisponivelException)
        {
            return false;
        }
    }

    public Task<bool> CredenciaisValidasAsync(string clientId, string clientSecret, CancellationToken ct) =>
        pluggy.CredenciaisValidasAsync(new(clientId, clientSecret), ct);

    /// <summary>As credenciais da conta da requisição (ou da tarefa), lidas uma vez por escopo.</summary>
    private async Task<CredenciaisPluggy> CredenciaisAsync(CancellationToken ct)
    {
        if (_credenciais is not null) return _credenciais;
        try
        {
            _credenciais = (await fonte.ResolverAsync(ct))?.Credenciais
                ?? throw new OpenFinanceIndisponivelException(
                    "Esta conta ainda não tem as credenciais do Meu Pluggy. Cadastre o Client ID e o Client Secret em Bancos conectados.");
        }
        catch (SegredoIndisponivelException e)
        {
            throw new OpenFinanceIndisponivelException($"{e.Message} Cadastre as credenciais do Meu Pluggy de novo em Bancos conectados.", e);
        }
        return _credenciais;
    }

    public async Task<string> CriarTokenDeConexaoAsync(string usuarioId, CancellationToken ct) =>
        await pluggy.CriarConnectTokenAsync(await CredenciaisAsync(ct), usuarioId, ct);

    public async Task<ItemExterno?> ObterItemAsync(string itemId, CancellationToken ct)
    {
        var item = await pluggy.GetAsync<PluggyItem>(await CredenciaisAsync(ct), $"/items/{Uri.EscapeDataString(itemId)}", ct, nuloSe404: true);
        return item is null
            ? null
            : new ItemExterno(item.Id, item.Connector?.Name ?? "Banco", item.Connector?.PrimaryColor, item.Status,
                              item.ExecutionStatus, item.LastUpdatedAt, item.ConsentExpiresAt);
    }

    public async Task<IReadOnlyList<ContaExterna>> ListarContasAsync(string itemId, CancellationToken ct)
    {
        var contas = await TodasAsPaginasAsync<PluggyAccount>($"/accounts?itemId={Uri.EscapeDataString(itemId)}", ct);
        return contas.Select(a => new ContaExterna(
            a.Id,
            a.Subtype switch
            {
                "CREDIT_CARD" => TipoConta.Cartao,
                "SAVINGS_ACCOUNT" => TipoConta.Poupanca,
                _ => a.Type == "CREDIT" ? TipoConta.Cartao : TipoConta.Corrente,
            },
            string.IsNullOrWhiteSpace(a.MarketingName) ? a.Name : a.MarketingName,
            a.Number,
            a.Balance,
            a.CreditData?.CreditLimit,
            a.BankData?.OverdraftUsedLimit,
            a.CreditData?.MinimumPayment,
            a.CreditData?.BalanceCloseDate is { } fecha ? DataLocal(fecha) : null,
            a.CreditData?.BalanceDueDate is { } vence ? DataLocal(vence) : null)).ToList();
    }

    public async Task<IReadOnlyList<TransacaoExterna>> ListarTransacoesAsync(string contaId, DateOnly desde, CancellationToken ct)
    {
        var credenciais = await CredenciaisAsync(ct);
        var resultado = new List<TransacaoExterna>();
        var consulta = $"?accountId={Uri.EscapeDataString(contaId)}&dateFrom={desde:yyyy-MM-dd}";

        // Paginação por cursor: "next" já é a query string da próxima página
        for (var paginas = 0; consulta is not null && paginas < 200; paginas++)
        {
            var pagina = await pluggy.GetAsync<PluggyCursor<PluggyTransaction>>(credenciais, $"/v2/transactions{consulta}", ct);
            foreach (var t in pagina?.Results ?? [])
                resultado.Add(Converter(t));
            consulta = string.IsNullOrEmpty(pagina?.Next) ? null : pagina.Next;
        }
        return resultado;
    }

    public async Task<IReadOnlyList<FaturaExterna>> ListarFaturasAsync(string contaId, CancellationToken ct)
    {
        var faturas = await TodasAsPaginasAsync<PluggyBill>($"/bills?accountId={Uri.EscapeDataString(contaId)}", ct);
        return faturas.Select(b => new FaturaExterna(
            b.Id,
            DataLocal(b.DueDate),
            b.TotalAmount,
            b.MinimumPaymentAmount,
            (b.FinanceCharges ?? []).Where(c => c.Type.StartsWith("LATE_PAYMENT", StringComparison.Ordinal)).Sum(c => c.Amount))).ToList();
    }

    public async Task<IReadOnlyList<InvestimentoExterno>> ListarInvestimentosAsync(string itemId, CancellationToken ct)
    {
        var investimentos = await TodasAsPaginasAsync<PluggyInvestment>($"/investments?itemId={Uri.EscapeDataString(itemId)}", ct);
        // TOTAL_WITHDRAWAL: resgatado por inteiro, não existe mais
        return investimentos.Select(i => new InvestimentoExterno(i.Id, i.Name, i.Type, i.Subtype, i.Balance, i.Status != "TOTAL_WITHDRAWAL")).ToList();
    }

    public async Task<IReadOnlyList<EmprestimoExterno>> ListarEmprestimosAsync(string itemId, CancellationToken ct)
    {
        var emprestimos = await TodasAsPaginasAsync<PluggyLoan>($"/loans?itemId={Uri.EscapeDataString(itemId)}", ct);
        return emprestimos.Select(l => new EmprestimoExterno(
            l.Id,
            l.ProductName,
            l.Kind,
            l.Payments?.ContractOutstandingBalance,
            TaxaMensal(l.InterestRates),
            l.Installments?.DueInstallments,
            l.ContractDate is { } d ? DataLocal(d) : null,
            l.ContractAmount,
            l.Installments?.TotalNumberOfInstallments,
            l.Installments?.PaidInstallments)).ToList();
    }

    internal static TransacaoExterna Converter(PluggyTransaction t)
    {
        // A Pluggy normaliza "type" (inclusive no cartão): CREDIT entrou, DEBIT saiu.
        // Sem "type", vale o sinal do valor.
        var direcao = t.Type switch
        {
            "CREDIT" => Direcao.Entrada,
            "DEBIT" => Direcao.Saida,
            _ => t.Amount < 0 ? Direcao.Saida : Direcao.Entrada,
        };
        return new TransacaoExterna(
            t.Id,
            DataLocal(t.Date),
            t.Description,
            t.DescriptionRaw,
            Math.Abs(t.Amount),
            direcao,
            t.Category,
            t.CategoryId,
            Confirmada: t.Status != "PENDING",
            MeioDePagamento: Meio(t.PaymentData?.PaymentMethod),
            // Quem está do outro lado: quem recebeu numa saída, quem pagou numa entrada
            Contraparte: (direcao == Direcao.Saida ? t.PaymentData?.Receiver?.Name : t.PaymentData?.Payer?.Name) is { } nome
                ? TransferenciaEntrePessoas.LimparContraparte(nome)
                : null);
    }

    /// <summary>PIX; TED, DOC e TEF viram TED; o resto (BOLETO...) fica como a Pluggy manda.</summary>
    internal static string? Meio(string? metodo) => metodo?.Trim().ToUpperInvariant() switch
    {
        null or "" => null,
        "PIX" => TransferenciaEntrePessoas.Pix,
        "TED" or "DOC" or "TEF" => TransferenciaEntrePessoas.Ted,
        "DEBIT" or "DEBIT_CARD" or "DEBITO" => TransferenciaEntrePessoas.Debito,
        var outro => outro.Length > 20 ? outro[..20] : outro,
    };

    /// <summary>Taxa pré-fixada do contrato, convertida para mensal (a Pluggy usa 1 = 100%).</summary>
    internal static decimal? TaxaMensal(IEnumerable<PluggyInterestRate>? taxas)
    {
        var taxa = taxas?.FirstOrDefault(t => t.PreFixedRate is > 0);
        if (taxa?.PreFixedRate is not { } valor) return null;
        return taxa.TaxPeriodicity == "MONTHLY" ? valor : IdentificacaoDividas.AnualParaMensal(valor);
    }

    /// <summary>Data no fuso de Brasília (a Pluggy manda em UTC: 03:00Z é meia-noite aqui).</summary>
    private static DateOnly DataLocal(DateTimeOffset instante) =>
        Brasilia.Data(instante);

    private async Task<List<T>> TodasAsPaginasAsync<T>(string caminho, CancellationToken ct)
    {
        var credenciais = await CredenciaisAsync(ct);
        var todos = new List<T>();
        var separador = caminho.Contains('?') ? '&' : '?';
        for (var pagina = 1; pagina <= 100; pagina++)
        {
            var resposta = await pluggy.GetAsync<PluggyPagina<T>>(credenciais, $"{caminho}{separador}pageSize={TamanhoPagina}&page={pagina}", ct);
            todos.AddRange(resposta?.Results ?? []);
            if (resposta is null || resposta.TotalPages <= pagina) break;
        }
        return todos;
    }
}
