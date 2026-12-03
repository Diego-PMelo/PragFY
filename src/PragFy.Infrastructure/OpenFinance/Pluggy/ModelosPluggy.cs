namespace PragFy.Infrastructure.OpenFinance.Pluggy;

// Formatos da API da Pluggy (OpenAPI oficial, components/schemas). Só os campos que o PragFy usa.

public sealed record PluggyConnector(string? Name, string? PrimaryColor);

public sealed record PluggyItem(
    string Id,
    PluggyConnector? Connector,
    string Status,
    string? ExecutionStatus,
    DateTimeOffset? LastUpdatedAt,
    DateTimeOffset? ConsentExpiresAt);

/// <summary>Resposta paginada por número de página (/accounts, /bills, /loans).</summary>
public sealed record PluggyPagina<T>(int Page, int TotalPages, List<T>? Results);

/// <summary>Resposta de /v2/transactions: <c>next</c> é a query string pronta da próxima página.</summary>
public sealed record PluggyCursor<T>(List<T>? Results, string? Next);

public sealed record PluggyBankData(decimal? OverdraftUsedLimit);

/// <summary>Do cartão: limite, pagamento mínimo e quando a fatura aberta fecha e vence.</summary>
public sealed record PluggyCreditData(decimal? CreditLimit, decimal? MinimumPayment, DateTimeOffset? BalanceCloseDate = null, DateTimeOffset? BalanceDueDate = null);

public sealed record PluggyAccount(
    string Id,
    string Type,
    string Subtype,
    string? Number,
    string Name,
    string? MarketingName,
    decimal Balance,
    PluggyBankData? BankData,
    PluggyCreditData? CreditData);

public sealed record PluggyTransaction(
    string Id,
    string Description,
    string? DescriptionRaw,
    decimal Amount,
    DateTimeOffset Date,
    string? Type,
    string? Status,
    string? Category,
    string? CategoryId,
    PluggyPaymentData? PaymentData = null);

/// <summary>Como foi o pagamento (PIX, TED, BOLETO...) e quem pagou e quem recebeu, quando o banco informa.</summary>
public sealed record PluggyPaymentData(string? PaymentMethod, PluggyParticipante? Payer, PluggyParticipante? Receiver);

public sealed record PluggyParticipante(string? Name);

public sealed record PluggyInvestment(
    string Id,
    string Name,
    string Type,
    string? Subtype,
    string? Status,
    decimal Balance);

public sealed record PluggyFinanceCharge(string Type, decimal Amount);

public sealed record PluggyBill(
    string Id,
    DateTimeOffset DueDate,
    decimal TotalAmount,
    decimal? MinimumPaymentAmount,
    List<PluggyFinanceCharge>? FinanceCharges);

public sealed record PluggyInterestRate(string? TaxPeriodicity, decimal? PreFixedRate, decimal? PostFixedRate);

public sealed record PluggyInstallments(int? DueInstallments, int? TotalNumberOfInstallments = null, int? PaidInstallments = null);

public sealed record PluggyLoanPayments(decimal? ContractOutstandingBalance);

public sealed record PluggyLoan(
    string Id,
    string ProductName,
    string? Type,
    string Kind,
    List<PluggyInterestRate>? InterestRates,
    PluggyInstallments? Installments,
    PluggyLoanPayments? Payments,
    DateTimeOffset? ContractDate = null,
    decimal? ContractAmount = null);
