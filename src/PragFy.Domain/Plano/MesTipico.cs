using PragFy.Domain;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Plano;

/// <summary>Como uma transação entra no mês típico.</summary>
public enum Natureza
{
    /// <summary>Se repete quase todo mês (salário, aluguel, escola, assinaturas).</summary>
    Fixo = 1,

    /// <summary>Muda de mês para mês (mercado, lanches, compras soltas).</summary>
    Variavel = 2,

    /// <summary>Muito acima do que costuma ser, ou marcada pelo usuário como "só desta vez".</summary>
    ForaDoPadrao = 3,

    /// <summary>13º, férias, FGTS: entra no mês, mas não no mês típico.</summary>
    RendaExtra = 4,
}

/// <summary>Algo que se repete, com o valor de um mês típico.</summary>
/// <param name="Chave">Identifica o grupo (descrição normalizada, ou a pessoa nos Pix).</param>
/// <param name="MesesPresentes">Em quantos dos meses analisados apareceu.</param>
/// <param name="DiaTipico">Dia do mês em que costuma cair.</param>
public sealed record ItemFixo(
    string Chave,
    Direcao Direcao,
    string Nome,
    string? CategoriaId,
    decimal ValorTipico,
    int MesesPresentes,
    int DiaTipico);

/// <summary>O que passou do padrão num mês e ficou fora do mês típico.</summary>
/// <param name="Mes">Primeiro dia do mês.</param>
public sealed record ItemForaDoPadrao(DateOnly Mes, Direcao Direcao, string Nome, string? CategoriaId, decimal Valor);

/// <summary>Uma entrada de renda extra (13º, férias, FGTS).</summary>
public sealed record ItemRendaExtra(DateOnly Data, string Nome, string CategoriaId, decimal Valor);

/// <summary>
/// O mês típico do usuário: o que é fixo, quanto costuma ser o variável e o que ficou de fora.
/// É a base do plano no lugar da média simples, que um repasse grande ou o 13º distorcem.
/// </summary>
/// <param name="PorPadroes">Falso com menos de <see cref="AnaliseDePadroes.MesesMinimos"/> meses: aí é a média simples.</param>
public sealed record PerfilDoMes(
    int MesesAnalisados,
    bool PorPadroes,
    decimal RendaFixa,
    decimal RendaVariavelTipica,
    decimal GastoFixo,
    decimal GastoVariavelTipico,
    decimal ParcelasTipicas,
    IReadOnlyList<ItemFixo> Fixos,
    IReadOnlyList<ItemForaDoPadrao> ForaDoPadrao,
    IReadOnlyList<ItemRendaExtra> RendaExtra)
{
    public decimal Renda => RendaFixa + RendaVariavelTipica;
    public decimal CustoDeVida => GastoFixo + GastoVariavelTipico;

    internal IReadOnlyDictionary<(Direcao, string), Grupo> Grupos { get; init; } = new Dictionary<(Direcao, string), Grupo>();

    /// <summary>
    /// Um mês normal dividido pelos destinos (contas da vida, escolhas, dívidas), com o que sobra em "ficou na conta".
    /// O mesmo formato do mês real, para comparar os dois.
    /// </summary>
    public IReadOnlyList<TotalPorDestino> Destinos { get; init; } = [];

    /// <summary>Fixo, variável, fora do padrão ou renda extra. Nulo para o que só muda de lugar (fatura, caixinha...) e para o dinheiro de empréstimo.</summary>
    public Natureza? Natureza(Transacao t)
    {
        var categoria = t.CategoriaId is null ? null : CatalogoCategorias.Obter(t.CategoriaId);
        if (AnaliseDePadroes.SoMudouDeLugar(t, categoria) || categoria?.ForaDoPlano == true) return null;
        if (categoria?.Extra == true) return Plano.Natureza.RendaExtra;
        if (t.SoDestaVez) return Plano.Natureza.ForaDoPadrao;
        if (!Grupos.TryGetValue((t.Direcao, AnaliseDePadroes.ChaveDoGrupo(t)), out var g) || !g.Fixo) return Plano.Natureza.Variavel;
        return g.Teto > 0 && t.Valor > g.Teto ? Plano.Natureza.ForaDoPadrao : Plano.Natureza.Fixo;
    }

    /// <summary>O grupo fixo da transação, se houver.</summary>
    public ItemFixo? FixoDe(Transacao t) =>
        Grupos.TryGetValue((t.Direcao, AnaliseDePadroes.ChaveDoGrupo(t)), out var g) && g.Fixo ? g.Item : null;

    internal sealed record Grupo(bool Fixo, decimal Teto, ItemFixo? Item);
}

public static class PerfilDoMesExtensoes
{
    /// <summary>A natureza da transação quando há padrões; nula com a média simples (poucos meses) ou sem perfil.</summary>
    public static Natureza? NaturezaPorPadroes(this PerfilDoMes? perfil, Transacao t) => perfil is { PorPadroes: true } ? perfil.Natureza(t) : null;
}

/// <summary>
/// Separa o que é fixo, o que é variável e o que fugiu do padrão, pelo histórico.
/// <list type="bullet">
/// <item>Fixo: o grupo (mesma descrição, ou a mesma pessoa nos Pix) aparece em pelo menos 2 de cada 3 meses.</item>
/// <item>Num mês em que passa de 1,5× a mediana mensal, a mediana fica no padrão e o resto vai para "fora do padrão".</item>
/// <item>Valor típico: a média, nos meses analisados, do que ficou no padrão (uma conta trimestral fica diluída por mês).</item>
/// <item>Variável: o resto, com o mesmo teto sobre o total de cada mês.</item>
/// <item>Renda extra (13º, férias, FGTS), o dinheiro de empréstimo e o que o usuário marcou como "só desta vez" ficam fora.</item>
/// </list>
/// </summary>
public static class AnaliseDePadroes
{
    public const int MesesMinimos = 3;
    public const decimal TetoSobreMediana = 1.5m;
    private static readonly string[] CategoriasDeDivida = ["parcelas", "juros"];

    /// <summary>
    /// O que não entra no mês típico: as transferências (no cartão, o pagamento recebido; na conta, entre contas e aplicações).
    /// O pagamento da fatura, saindo da conta, entra: é quando a compra no cartão sai de fato.
    /// </summary>
    internal static bool SoMudouDeLugar(Transacao t, Categoria? categoria) =>
        t.NoCartao ? categoria?.Tipo == TipoMovimento.Transferencia : !CalculoResumoMensal.ContaNoMes(t);

    /// <summary>Mesma descrição; nos Pix entre pessoas, a mesma pessoa (o banco varia o texto, com e sem CPF).</summary>
    public static string ChaveDoGrupo(Transacao t) =>
        TransferenciaEntrePessoas.NomeDaPessoa(t.DescricaoDoBanco, t.Direcao) is { } pessoa
            ? "pessoa " + NormalizacaoDescricao.Chave(pessoa)
            : t.ChaveDescricao;

    /// <param name="transacoes">Transações dos meses analisados (sem as futuras).</param>
    /// <param name="meses">Os meses analisados, cada um pelo seu primeiro dia.</param>
    /// <param name="regras">Escolhas do usuário por grupo: fixo ou variável.</param>
    public static PerfilDoMes Analisar(
        IEnumerable<Transacao> transacoes,
        IReadOnlyList<DateOnly> meses,
        IReadOnlyDictionary<(Direcao, string), NaturezaDoGrupo>? regras = null)
    {
        regras ??= new Dictionary<(Direcao, string), NaturezaDoGrupo>();
        var n = meses.Count;
        var porPadroes = n >= MesesMinimos;
        var foraDoPadrao = new List<ItemForaDoPadrao>();
        var rendaExtra = new List<ItemRendaExtra>();
        var contam = new List<Transacao>();

        foreach (var t in transacoes)
        {
            var categoria = t.CategoriaId is null ? null : CatalogoCategorias.Obter(t.CategoriaId);
            if (SoMudouDeLugar(t, categoria) || categoria?.ForaDoPlano == true) continue;
            if (!meses.Contains(Meses.Inicio(t.Data))) continue;
            // A compra no cartão não conta no mês (conta o pagamento da fatura), mas entra nos grupos: a fatura usa
            // o que se repete todo mês para separar os fixos (assinaturas) das compras
            if (t.NoCartao)
            {
                if (!t.SoDestaVez && categoria?.Extra != true) contam.Add(t);
                continue;
            }
            if (categoria?.Extra == true) rendaExtra.Add(new(t.Data, t.DescricaoParaExibir, categoria.Id, t.Valor));
            else if (t.SoDestaVez) foraDoPadrao.Add(new(Meses.Inicio(t.Data), t.Direcao, t.DescricaoParaExibir, t.CategoriaId, t.Valor));
            else contam.Add(t);
        }

        if (n == 0)
            return new PerfilDoMes(0, false, 0, 0, 0, 0, 0, [], foraDoPadrao, rendaExtra);

        decimal rendaFixa = 0, gastoFixo = 0, parcelas = 0;
        var fixos = new List<ItemFixo>();
        var grupos = new Dictionary<(Direcao, string), PerfilDoMes.Grupo>();
        var variavelPorMes = new Dictionary<Direcao, decimal[]> { [Direcao.Entrada] = new decimal[n], [Direcao.Saida] = new decimal[n] };
        var variaveis = new List<Transacao>();

        var destinoDosFixos = new List<(ItemFixo Item, Destino Destino)>();
        foreach (var g in contam.GroupBy(t => (t.Direcao, Chave: ChaveDoGrupo(t))))
        {
            var presentes = meses.Count(m => g.Any(t => Meses.Inicio(t.Data) == m));
            regras.TryGetValue((g.Key.Direcao, g.Key.Chave), out var escolha);
            var fixo = porPadroes && escolha switch
            {
                NaturezaDoGrupo.Fixo => true,
                NaturezaDoGrupo.Variavel => false,
                _ => presentes >= Math.Max(MesesMinimos, (int)Math.Ceiling(2m * n / 3)),
            };
            // Só o que saiu da conta entra nos totais; o que é só do cartão fica só nos grupos
            var naConta = g.Where(t => !t.NoCartao).ToList();
            if (naConta.Count == 0)
            {
                var doCartao = meses.Select(m => g.Where(t => Meses.Inicio(t.Data) == m).Sum(t => t.Valor)).ToArray();
                grupos[g.Key] = new(fixo, fixo ? Mediana(doCartao) * TetoSobreMediana : 0, null);
                continue;
            }
            var porMes = meses.Select(m => naConta.Where(t => Meses.Inicio(t.Data) == m).Sum(t => t.Valor)).ToArray();
            var recente = naConta.OrderByDescending(t => t.Data).First();

            if (!fixo)
            {
                for (var i = 0; i < n; i++) variavelPorMes[g.Key.Direcao][i] += porMes[i];
                variaveis.AddRange(naConta);
                grupos[g.Key] = new(false, 0, null);
                continue;
            }

            var mediana = Mediana(porMes);
            var teto = mediana * TetoSobreMediana;
            decimal noPadrao = 0;
            for (var i = 0; i < n; i++)
            {
                if (mediana > 0 && porMes[i] > teto)
                {
                    noPadrao += mediana;
                    foraDoPadrao.Add(new(meses[i], g.Key.Direcao, recente.DescricaoParaExibir, recente.CategoriaId, porMes[i] - mediana));
                }
                else noPadrao += porMes[i];
            }

            var item = new ItemFixo(g.Key.Chave, g.Key.Direcao, recente.DescricaoParaExibir, recente.CategoriaId,
                decimal.Round(noPadrao / n, 2), presentes, (int)Mediana(g.Select(t => (decimal)t.Data.Day).ToArray()));
            fixos.Add(item);
            if (g.Key.Direcao == Direcao.Saida) destinoDosFixos.Add((item, Categorias.Destinos.DaTransacao(recente) ?? Destino.Outros));
            grupos[g.Key] = new(true, teto, item);

            if (g.Key.Direcao == Direcao.Entrada) rendaFixa += item.ValorTipico;
            else if (CategoriasDeDivida.Contains(item.CategoriaId)) parcelas += item.ValorTipico;
            else gastoFixo += item.ValorTipico;
        }

        decimal VariavelTipico(Direcao direcao)
        {
            var porMes = variavelPorMes[direcao];
            if (!porPadroes) return porMes.Sum() / n;
            var mediana = Mediana(porMes);
            decimal soma = 0;
            for (var i = 0; i < n; i++)
            {
                // Mediana zero: na maioria dos meses não houve nada, então o que houve foi esporádico
                if (porMes[i] > mediana * TetoSobreMediana)
                {
                    soma += mediana;
                    var excedente = porMes[i] - mediana;
                    // Um lançamento grande explica o mês: é ele que aparece
                    var maior = variaveis.Where(t => t.Direcao == direcao && Meses.Inicio(t.Data) == meses[i]).MaxBy(t => t.Valor);
                    var nome = maior is not null && maior.Valor >= excedente / 2 ? maior.DescricaoParaExibir
                        : direcao == Direcao.Entrada ? "Entradas variáveis acima do normal" : "Gastos variáveis acima do normal";
                    foraDoPadrao.Add(new(meses[i], direcao, nome, maior?.CategoriaId, excedente));
                }
                else soma += porMes[i];
            }
            return soma / n;
        }

        var rendaVariavel = decimal.Round(VariavelTipico(Direcao.Entrada), 2);
        var gastoVariavel = decimal.Round(VariavelTipico(Direcao.Saida), 2);

        // Por destino e categoria: o fixo de cada uma, mais o variável típico repartido pelo peso de cada categoria no variável
        // do período. O destino vem da transação: o mesmo bar vai para Transações no débito.
        var porCategoria = destinoDosFixos
            .GroupBy(f => (f.Destino, Categoria: f.Item.CategoriaId ?? ""))
            .ToDictionary(g => g.Key, g => g.Sum(f => f.Item.ValorTipico));
        var variavelSaida = variaveis.Where(t => t.Direcao == Direcao.Saida).ToList();
        var totalVariavel = variavelSaida.Sum(t => t.Valor);
        if (totalVariavel > 0)
            foreach (var g in variavelSaida.GroupBy(t => (Destino: Categorias.Destinos.DaTransacao(t) ?? Destino.Outros, Categoria: t.CategoriaId ?? "")))
                porCategoria[g.Key] = porCategoria.GetValueOrDefault(g.Key) + decimal.Round(gastoVariavel * g.Sum(t => t.Valor) / totalVariavel, 2);
        var porDestino = porCategoria
            .GroupBy(kv => kv.Key.Destino)
            .ToDictionary(g => g.Key, g => g.Select(kv => new TotalPorCategoria(kv.Key.Categoria, kv.Value)).Where(c => c.Total > 0).OrderByDescending(c => c.Total).ToList());

        return new PerfilDoMes(n, porPadroes, rendaFixa, rendaVariavel, gastoFixo, gastoVariavel, parcelas,
            fixos.OrderBy(f => f.Direcao).ThenByDescending(f => f.ValorTipico).ToList(),
            foraDoPadrao.OrderByDescending(f => f.Valor).ToList(),
            rendaExtra.OrderByDescending(r => r.Data).ToList())
        {
            Grupos = grupos,
            Destinos = CalculoResumoMensal.MontarDestinos(rendaFixa + rendaVariavel, porDestino, 0),
        };
    }

    /// <summary>Os últimos <paramref name="quantos"/> meses completos antes de <paramref name="hoje"/>, a partir do primeiro mês com dados.</summary>
    public static IReadOnlyList<DateOnly> MesesCompletos(DateOnly hoje, int quantos, DateOnly? primeiroDado)
    {
        var fim = Meses.Inicio(hoje);
        var inicio = fim.AddMonths(-quantos);
        if (primeiroDado is { } p && Meses.Inicio(p) > inicio) inicio = Meses.Inicio(p);
        var meses = new List<DateOnly>();
        for (var m = inicio; m < fim; m = m.AddMonths(1)) meses.Add(m);
        return meses;
    }

    private static decimal Mediana(decimal[] valores)
    {
        if (valores.Length == 0) return 0;
        var o = valores.Order().ToArray();
        var meio = o.Length / 2;
        return o.Length % 2 == 1 ? o[meio] : (o[meio - 1] + o[meio]) / 2;
    }
}
