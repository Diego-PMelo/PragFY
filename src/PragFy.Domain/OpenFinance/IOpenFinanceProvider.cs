namespace PragFy.Domain.OpenFinance;

/// <summary>Sentido do dinheiro do ponto de vista do usuário.</summary>
public enum Direcao
{
    Entrada = 1,
    Saida = 2,
}

public static class DirecaoExtensoes
{
    /// <summary>O valor visto como gasto: a saída soma, a entrada (estorno, pagamento) desconta.</summary>
    public static decimal ComoGasto(this Direcao direcao, decimal valor) => direcao == Direcao.Saida ? valor : -valor;
}

public enum TipoConta
{
    Corrente = 1,
    Poupanca = 2,
    Cartao = 3,
}

/// <summary>Uma conexão (item) com um banco, como o agregador a descreve.</summary>
public sealed record ItemExterno(
    string Id,
    string Banco,
    string? CorBanco,
    string Status,
    string? StatusExecucao,
    DateTimeOffset? AtualizadoNoBancoEm,
    DateTimeOffset? AutorizacaoExpiraEm);

public sealed record ContaExterna(
    string Id,
    TipoConta Tipo,
    string Nome,
    string? Numero,
    decimal Saldo,
    decimal? LimiteCredito,
    decimal? ChequeEspecialUsado,
    decimal? PagamentoMinimo,
    DateOnly? FechamentoFatura = null,
    DateOnly? VencimentoFatura = null);

/// <summary>Valor sempre positivo; o sentido vem em <see cref="Direcao"/>.</summary>
public sealed record TransacaoExterna(
    string Id,
    DateOnly Data,
    string Descricao,
    string? DescricaoOriginal,
    decimal Valor,
    Direcao Direcao,
    string? CategoriaAgregador,
    string? CategoriaAgregadorId,
    bool Confirmada,
    string? MeioDePagamento = null,
    string? Contraparte = null);

public sealed record FaturaExterna(
    string Id,
    DateOnly Vencimento,
    decimal Total,
    decimal? PagamentoMinimo,
    decimal EncargosDeAtraso);

public sealed record EmprestimoExterno(
    string Id,
    string Produto,
    string Tipo,
    decimal? SaldoDevedor,
    decimal? TaxaMensal,
    int? ParcelasRestantes,
    DateOnly? DataContratacao = null,
    decimal? ValorContratado = null,
    int? ParcelasTotal = null,
    int? ParcelasPagas = null);

/// <summary>Aplicação no banco (caixinha, CDB, fundo...). Saldo líquido de impostos e taxas.</summary>
public sealed record InvestimentoExterno(
    string Id,
    string Nome,
    string Tipo,
    string? Subtipo,
    decimal Saldo,
    bool Ativo);

/// <summary>
/// Porta de entrada do Open Finance (docs/decisoes.md #1, #9 e #10). Na edição Pessoal é o Meu Pluggy;
/// na Comercial será o plano pago da Pluggy. O resto do sistema não sabe qual está em uso.
/// </summary>
public interface IOpenFinanceProvider
{
    /// <summary>A conta logada (ou a da tarefa) tem credenciais para ler os bancos dela.</summary>
    Task<bool> ConfiguradoAsync(CancellationToken ct);

    /// <summary>O agregador aceita estas credenciais? Falso quando ele recusa.</summary>
    Task<bool> CredenciaisValidasAsync(string clientId, string clientSecret, CancellationToken ct);

    /// <summary>
    /// Token curto do widget do agregador, para a conta conectar os bancos sem sair do app.
    /// No Meu Pluggy, abre o widget da Pluggy com as credenciais da própria conta.
    /// </summary>
    Task<string> CriarTokenDeConexaoAsync(string usuarioId, CancellationToken ct);

    /// <summary>Dados do item, ou nulo se não existir ou não pertencer a estas credenciais.</summary>
    Task<ItemExterno?> ObterItemAsync(string itemId, CancellationToken ct);

    Task<IReadOnlyList<ContaExterna>> ListarContasAsync(string itemId, CancellationToken ct);

    Task<IReadOnlyList<TransacaoExterna>> ListarTransacoesAsync(string contaId, DateOnly desde, CancellationToken ct);

    Task<IReadOnlyList<FaturaExterna>> ListarFaturasAsync(string contaId, CancellationToken ct);

    /// <summary>Caixinhas e aplicações do item (no Nubank, as caixinhas vêm como CDB).</summary>
    Task<IReadOnlyList<InvestimentoExterno>> ListarInvestimentosAsync(string itemId, CancellationToken ct);

    Task<IReadOnlyList<EmprestimoExterno>> ListarEmprestimosAsync(string itemId, CancellationToken ct);
}

/// <summary>Credenciais ausentes ou recusadas pelo agregador.</summary>
public class OpenFinanceIndisponivelException(string mensagem, Exception? interna = null) : Exception(mensagem, interna);
