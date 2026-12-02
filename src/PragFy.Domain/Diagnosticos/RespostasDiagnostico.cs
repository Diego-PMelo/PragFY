namespace PragFy.Domain.Diagnosticos;

/// <summary>
/// Respostas do diagnóstico como o usuário as envia. Renda, custo de vida e reserva são
/// estimativas informadas; com o Open Finance (Marco 3) elas passam a vir das contas.
/// </summary>
public sealed record RespostasDiagnostico(
    string Vinculo,
    string Dependentes,
    string GastoGrande,
    string OutraDivida,
    string Investe,
    IReadOnlyList<string> Objetivos,
    string ReacaoQueda,
    string Experiencia,
    decimal? RendaMensal,
    decimal? CustoDeVidaMensal,
    decimal? ReservaAtual,
    string? TextoLivre)
{
    public const int TamanhoMaximoTextoLivre = 500;
    public const decimal ValorMaximo = 10_000_000m;

    /// <summary>Erros de validação por campo. Vazio quando as respostas são válidas.</summary>
    public IReadOnlyDictionary<string, string[]> Validar()
    {
        var erros = new Dictionary<string, string[]>();

        Opcao(erros, "vinculo", Vinculo, OpcoesDiagnostico.Vinculo);
        Opcao(erros, "dependentes", Dependentes, OpcoesDiagnostico.Dependentes);
        Opcao(erros, "gastoGrande", GastoGrande, OpcoesDiagnostico.GastoGrande);
        Opcao(erros, "outraDivida", OutraDivida, OpcoesDiagnostico.OutraDivida);
        Opcao(erros, "investe", Investe, OpcoesDiagnostico.Investe);
        Opcao(erros, "reacaoQueda", ReacaoQueda, OpcoesDiagnostico.ReacaoQueda);
        Opcao(erros, "experiencia", Experiencia, OpcoesDiagnostico.Experiencia);

        var objetivosValidos = OpcoesDiagnostico.Objetivos.Select(o => o.Id).ToHashSet();
        if (Objetivos is null || Objetivos.Count == 0)
            erros["objetivos"] = ["Escolha ao menos um objetivo."];
        else if (Objetivos.Any(o => !objetivosValidos.Contains(o)))
            erros["objetivos"] = ["Há um objetivo que não existe."];
        else if (Objetivos.Distinct().Count() != Objetivos.Count)
            erros["objetivos"] = ["Há objetivos repetidos."];

        Valor(erros, "rendaMensal", RendaMensal);
        Valor(erros, "custoDeVidaMensal", CustoDeVidaMensal);
        Valor(erros, "reservaAtual", ReservaAtual);

        if (TextoLivre is { Length: > TamanhoMaximoTextoLivre })
            erros["textoLivre"] = [$"Use no máximo {TamanhoMaximoTextoLivre} caracteres."];

        return erros;
    }

    private static void Opcao(Dictionary<string, string[]> erros, string campo, string valor, IReadOnlyList<Opcao> opcoes)
    {
        if (!opcoes.Any(o => o.Id == valor))
            erros[campo] = ["Escolha uma das opções."];
    }

    private static void Valor(Dictionary<string, string[]> erros, string campo, decimal? valor)
    {
        if (valor is < 0 or > ValorMaximo)
            erros[campo] = ["Informe um valor entre R$ 0 e R$ 10 milhões."];
        else if (valor is { } v && decimal.Round(v, 2) != v)
            erros[campo] = ["Use no máximo 2 casas decimais."];
    }
}
