namespace PragFy.Domain.Plano;

public sealed record MetaReserva(string Nome, decimal Valor, string Descricao, decimal Progresso, int? MesesParaChegar);

public sealed record PlanoReserva(decimal GuardarPorMes, decimal ReservaAtual, IReadOnlyList<MetaReserva> Metas);

public static class CalculoReserva
{
    /// <summary>Reserva em 3 metas: colchão de R$ 500, 1 mês de gastos e a reserva completa.</summary>
    public static PlanoReserva Calcular(SituacaoFinanceira s, decimal guardarPorMes)
    {
        var guardar = Math.Max(0, guardarPorMes);
        MetaReserva Meta(string nome, decimal valor, string descricao)
        {
            var falta = Math.Max(0, valor - s.ReservaAtual);
            return new(nome, decimal.Round(valor, 2), descricao,
                valor <= 0 ? 1 : Math.Min(1, decimal.Round(s.ReservaAtual / valor, 4)),
                falta == 0 ? 0 : guardar > 0 ? (int)Math.Ceiling(falta / guardar) : null);
        }

        return new PlanoReserva(guardar, s.ReservaAtual,
        [
            Meta("Colchão inicial", RegrasDoPlano.ColchaoInicial, "Para um imprevisto pequeno: remédio, conserto, botijão."),
            Meta("1 mês de gastos", s.CustoDeVidaMensal, "Já dá para respirar se a renda atrasar."),
            Meta("Reserva completa", s.MetaReserva,
                $"{s.MesesReservaMeta} meses de gastos{(s.RendaVariavel ? " (renda variável pede mais folga)" : "")}."),
        ]);
    }
}

public enum PerfilInvestidor
{
    Conservador = 1,
    Moderado = 2,
    Arrojado = 3,
}

/// <summary>Classe de investimento. O PragFy mostra só proporções por classe, nunca produtos (docs/decisoes.md #11, CVM).</summary>
public sealed record ClasseInvestimento(string Id, string Nome, string Cor, int Risco);

public sealed record FatiaCarteira(ClasseInvestimento Classe, int Percentual, decimal ValorDoMes);

public sealed record PlanoCarteira(
    PerfilInvestidor Perfil,
    decimal SobraDoMes,
    decimal AporteReserva,
    decimal AporteCarteira,
    IReadOnlyList<FatiaCarteira> Fatias,
    IReadOnlyList<string> Ajustes);

public static class CalculoCarteira
{
    public static readonly IReadOnlyList<ClasseInvestimento> Classes =
    [
        new("renda-fixa", "Renda Fixa", "#1d9e63", 2),
        new("fiis", "Fundos Imobiliários", "#d97706", 3),
        new("acoes", "Ações", "#3355ff", 4),
        new("internacional", "Internacional", "#0891b2", 4),
        new("cripto", "Criptoativos", "#8b5cf6", 5),
    ];

    /// <summary>Proporções-base por perfil, as mesmas do protótipo (prototipo/js/data.js, PERFIS).</summary>
    private static readonly IReadOnlyDictionary<PerfilInvestidor, int[]> Base = new Dictionary<PerfilInvestidor, int[]>
    {
        [PerfilInvestidor.Conservador] = [80, 8, 7, 5, 0],
        [PerfilInvestidor.Moderado] = [50, 15, 20, 12, 3],
        [PerfilInvestidor.Arrojado] = [25, 15, 35, 20, 5],
    };

    private static readonly IReadOnlyDictionary<string, (string Nome, string Prazo)> ObjetivosDeMedioPrazo = new Dictionary<string, (string, string)>
    {
        ["imovel"] = ("comprar imóvel", "5 anos"),
        ["carro"] = ("trocar de carro", "3 anos"),
        ["estudos"] = ("estudos", "2 anos"),
    };

    /// <summary>Perfil pela reação a uma queda de 20%: vender tudo, esperar preocupado ou aproveitar.</summary>
    public static PerfilInvestidor Perfil(string? reacaoQueda) => reacaoQueda switch
    {
        "venderia" => PerfilInvestidor.Conservador,
        "tranquilo" => PerfilInvestidor.Arrojado,
        _ => PerfilInvestidor.Moderado,
    };

    public static PlanoCarteira Calcular(SituacaoFinanceira s, string? reacaoQueda, IReadOnlyList<string> objetivos, string? textoLivre)
    {
        var perfil = Perfil(reacaoQueda);
        var aloc = Base[perfil].ToArray();
        var ajustes = new List<string>();

        // Objetivo de médio prazo pede mais previsibilidade: 5 pontos para a renda fixa
        var medio = objetivos.FirstOrDefault(ObjetivosDeMedioPrazo.ContainsKey);
        if (medio is not null)
        {
            var movido = 0;
            foreach (var (indice, pontos) in new[] { (2, 2), (3, 2), (4, 1) })
            {
                var t = Math.Min(pontos, aloc[indice]);
                aloc[indice] -= t;
                movido += t;
            }
            if (movido < 5) { aloc[2] -= 5 - movido; movido = 5; }
            aloc[0] += movido;
            var (nome, prazo) = ObjetivosDeMedioPrazo[medio];
            ajustes.Add($"Renda Fixa +{movido} pontos: o objetivo \"{nome}\" é em {prazo} e precisa de mais previsibilidade.");
        }

        if (perfil != PerfilInvestidor.Conservador && textoLivre?.Contains("medo", StringComparison.OrdinalIgnoreCase) == true)
            ajustes.Add("Você disse que tem medo de perder o que juntou: vale começar pelas classes de risco mais baixo e aumentar aos poucos.");

        var sobra = Math.Max(0, s.ResultadoMensal);
        var faltaReserva = Math.Max(0, s.MetaReserva - s.ReservaAtual);
        var aporteReserva = decimal.Round(Math.Min(faltaReserva, sobra * RegrasDoPlano.ParteDaSobraParaReserva), 2);
        if (aporteReserva > 0)
            ajustes.Add($"Metade da sobra vai para completar a reserva de {s.MesesReservaMeta} meses; quando ela estiver pronta, tudo vai para a carteira.");
        var aporteCarteira = sobra - aporteReserva;

        var fatias = Classes.Select((c, i) => new FatiaCarteira(c, aloc[i], decimal.Round(aporteCarteira * aloc[i] / 100m, 2)))
                            .Where(f => f.Percentual > 0).ToList();
        return new PlanoCarteira(perfil, sobra, aporteReserva, aporteCarteira, fatias, ajustes);
    }
}
