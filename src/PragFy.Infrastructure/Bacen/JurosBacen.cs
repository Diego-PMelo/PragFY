using System.Globalization;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using PragFy.Domain.Plano;

namespace PragFy.Infrastructure.Bacen;

/// <summary>Guarda a última referência de juros por algumas horas (o Bacen publica uma vez por semana).</summary>
public sealed class CacheJurosBacen
{
    public static readonly TimeSpan Validade = TimeSpan.FromHours(12);

    public SemaphoreSlim Trava { get; } = new(1, 1);
    public ReferenciaJuros? Valor { get; set; }
    public DateTimeOffset ExpiraEm { get; set; }
}

/// <summary>
/// Taxas de juros de pessoa física por instituição, da API Olinda do Banco Central
/// (dados abertos, sem autenticação): serviço taxaJuros v2, TaxasJurosDiariaPorInicioPeriodo.
/// Usa o período semanal mais recente e calcula a mediana de cada modalidade.
/// </summary>
public sealed class JurosBacen(HttpClient http, CacheJurosBacen cache, TimeProvider relogio, ILogger<JurosBacen> log) : IJurosDeMercado
{
    private const string Servico = "/olinda/servico/taxaJuros/versao/v2/odata/TaxasJurosDiariaPorInicioPeriodo";
    private const string PessoaFisica = "PESSOA FÍSICA";

    /// <summary>Nomes das modalidades como o Banco Central publica.</summary>
    internal static readonly IReadOnlyDictionary<string, ModalidadeCredito> Modalidades = new Dictionary<string, ModalidadeCredito>
    {
        ["Cartão de crédito - rotativo total - Prefixado"] = ModalidadeCredito.CartaoRotativo,
        ["Cartão de crédito - parcelado - Prefixado"] = ModalidadeCredito.CartaoParcelado,
        ["Cheque especial - Prefixado"] = ModalidadeCredito.ChequeEspecial,
        ["Crédito pessoal não consignado - Prefixado"] = ModalidadeCredito.PessoalNaoConsignado,
        ["Crédito pessoal consignado privado - Prefixado"] = ModalidadeCredito.ConsignadoPrivado,
        ["Crédito pessoal consignado público - Prefixado"] = ModalidadeCredito.ConsignadoPublico,
        ["Crédito pessoal consignado INSS - Prefixado"] = ModalidadeCredito.ConsignadoInss,
    };

    private sealed record Resposta<T>(List<T> Value);
    private sealed record Periodo(string InicioPeriodo, string FimPeriodo);
    private sealed record Linha(string Modalidade, string InstituicaoFinanceira, decimal TaxaJurosAoMes);

    public async Task<ReferenciaJuros?> ObterAsync(CancellationToken ct)
    {
        if (cache.Valor is not null && cache.ExpiraEm > relogio.GetUtcNow())
            return cache.Valor;

        await cache.Trava.WaitAsync(ct);
        try
        {
            if (cache.Valor is not null && cache.ExpiraEm > relogio.GetUtcNow())
                return cache.Valor;

            var referencia = await BuscarAsync(ct);
            if (referencia is not null)
            {
                cache.Valor = referencia;
                cache.ExpiraEm = relogio.GetUtcNow() + CacheJurosBacen.Validade;
            }
            return referencia ?? cache.Valor;   // fora do ar: usa a última que tiver
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            log.LogWarning(e, "Não foi possível consultar as taxas de juros do Banco Central");
            return cache.Valor;
        }
        finally
        {
            cache.Trava.Release();
        }
    }

    private async Task<ReferenciaJuros?> BuscarAsync(CancellationToken ct)
    {
        var filtroPf = $"Segmento eq '{PessoaFisica}'";
        var ultimo = await http.GetFromJsonAsync<Resposta<Periodo>>(
            $"{Servico}?$format=json&$top=1&$orderby=InicioPeriodo desc&$select=InicioPeriodo,FimPeriodo&$filter={Uri.EscapeDataString(filtroPf)}", ct);
        var periodo = ultimo?.Value.FirstOrDefault();
        if (periodo is null) return null;

        var filtro = $"InicioPeriodo eq '{periodo.InicioPeriodo}' and {filtroPf}";
        var dados = await http.GetFromJsonAsync<Resposta<Linha>>(
            $"{Servico}?$format=json&$top=10000&$select=Modalidade,InstituicaoFinanceira,TaxaJurosAoMes&$filter={Uri.EscapeDataString(filtro)}", ct);

        return Montar(periodo.InicioPeriodo, periodo.FimPeriodo, dados?.Value ?? []);
    }

    internal static ReferenciaJuros? Montar(string inicio, string fim, IEnumerable<(string Modalidade, string Instituicao, decimal TaxaAoMesPercentual)> linhas)
    {
        var porModalidade = linhas
            .Where(l => Modalidades.ContainsKey(l.Modalidade))
            .GroupBy(l => Modalidades[l.Modalidade])
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var taxas = g.Select(l => new TaxaInstituicao(l.Instituicao, decimal.Round(l.TaxaAoMesPercentual / 100m, 6))).ToList();
                    return new TaxasModalidade(Mediana(taxas.Select(t => t.TaxaMensal)), taxas);
                });

        return porModalidade.Count == 0
            ? null
            : new ReferenciaJuros(
                DateOnly.ParseExact(inicio, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateOnly.ParseExact(fim, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                porModalidade);
    }

    private static ReferenciaJuros? Montar(string inicio, string fim, List<Linha> linhas) =>
        Montar(inicio, fim, linhas.Select(l => (l.Modalidade, l.InstituicaoFinanceira, l.TaxaJurosAoMes)));

    internal static decimal Mediana(IEnumerable<decimal> valores)
    {
        var v = valores.Order().ToList();
        if (v.Count == 0) return 0;
        return v.Count % 2 == 1 ? v[v.Count / 2] : decimal.Round((v[v.Count / 2 - 1] + v[v.Count / 2]) / 2, 6);
    }
}
