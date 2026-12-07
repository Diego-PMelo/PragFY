using System.Text.Json.Serialization;

namespace PragFy.Infrastructure.OpenFinance.Belvo;

// Formatos da API da Belvo para o Open Finance Brasil (OpenAPI oficial, BelvoOpenApiSpec). Só os campos que o PragFy usa.
// Os nomes em snake_case vêm das opções de JSON do ClienteBelvo.

/// <summary>Resposta paginada: <c>next</c> é a URL completa da próxima página.</summary>
public sealed record BelvoPagina<T>(int Count, string? Next, List<T>? Results);

/// <summary>Uma conexão com um banco. <c>status</c>: valid, invalid, unconfirmed ou token_required.</summary>
public sealed record BelvoLink(
    string Id,
    string Institution,
    string? AccessMode,
    string? Status,
    string? ExternalId,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? LastAccessedAt);

public sealed record BelvoInstituicao(string Name, string? DisplayName, string? PrimaryColor);

public sealed record BelvoSaldo(decimal? Current, decimal? Available);

/// <summary>Cheque especial: contratado, usado e o usado além do contratado.</summary>
public sealed record BelvoChequeEspecial(decimal? Arranged, decimal? Used, decimal? Unarranged);

public sealed record BelvoDadosDeCredito(decimal? CreditLimit, decimal? MinimumPayment);

public sealed record BelvoDadosDaTaxa(string? Type, decimal? PreFixedRate);

public sealed record BelvoTaxaDeJuros(string? Type, BelvoDadosDaTaxa? InterestRateData);

public sealed record BelvoDadosDoEmprestimo(
    decimal? ContractAmount,
    decimal? OutstandingBalance,
    List<BelvoTaxaDeJuros>? InterestRates,
    int? NumberOfInstallmentsTotal,
    int? NumberOfInstallmentsOutstanding,
    int? NumberOfInstallmentsPaid,
    string? ContractStartDate);

/// <summary>
/// Conta, cartão ou contrato de crédito. <c>category</c>: CHECKING_ACCOUNT, SAVINGS_ACCOUNT, CREDIT_CARD,
/// LOAN_ACCOUNT, FINANCING_ACCOUNT, INVOICE_FINANCING_ACCOUNT, ADVANCE_DEPOSIT_ACCOUNT, INVESTMENT_ACCOUNT...
/// </summary>
public sealed record BelvoConta(
    string Id,
    string? Link,
    string? Category,
    string? Name,
    string? Number,
    BelvoSaldo? Balance,
    BelvoChequeEspecial? Overdraft,
    BelvoDadosDeCredito? CreditData,
    BelvoDadosDoEmprestimo? LoanData);

/// <summary>Só o id da conta dentro de uma transação ou fatura (a Belvo manda a conta inteira).</summary>
public sealed record BelvoRefConta(string Id);

public sealed record BelvoLoja(string? MerchantName);

/// <summary>
/// Valor sempre positivo; o sentido vem em <c>type</c> (INFLOW/OUTFLOW). <c>operation_type</c> segue o Open Finance
/// Brasil (PIX, TED, DOC, TRANSFERENCIA_MESMA_INSTITUICAO, BOLETO, CARTAO...).
/// </summary>
public sealed record BelvoTransacao(
    string Id,
    BelvoRefConta? Account,
    string ValueDate,
    decimal Amount,
    string? Type,
    string? Status,
    string? Description,
    string? Category,
    string? Subcategory,
    string? OperationType,
    BelvoLoja? Merchant);

public sealed record BelvoEncargo(string? Type, decimal? Amount);

public sealed record BelvoFatura(
    string Id,
    BelvoRefConta? Account,
    string? DueDate,
    decimal? TotalAmount,
    decimal? MinimumAmount,
    List<BelvoEncargo>? FinanceCharges);

public sealed record BelvoSaldoDoInvestimento(decimal? GrossValue, decimal? NetValue);

/// <summary>
/// Aplicação. <c>type</c>: FIXED_INCOME_BANKING (CDB, RDB, LCI, LCA), FIXED_INCOME_CREDIT (DEBENTURES, CRI, CRA),
/// VARIABLE_INCOME, TREASURY_BOND ou INVESTMENT_FUND.
/// </summary>
public sealed record BelvoInvestimento(string Id, string? Type, string? ProductName, BelvoSaldoDoInvestimento? Balance);

/// <summary>
/// Corpo dos webhooks (historical_update, new_transactions_available, openfinance_consent_expired...). Os nomes vão
/// explícitos porque quem lê é o endpoint da API, com as opções de JSON dela.
/// </summary>
public sealed record BelvoWebhook(
    [property: JsonPropertyName("webhook_id")] string? WebhookId,
    [property: JsonPropertyName("webhook_type")] string? WebhookType,
    [property: JsonPropertyName("webhook_code")] string? WebhookCode,
    [property: JsonPropertyName("link_id")] string? LinkId,
    [property: JsonPropertyName("external_id")] string? ExternalId);
