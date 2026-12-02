namespace PragFy.Domain.Diagnosticos;

public sealed record Opcao(string Id, string Rotulo, string? Detalhe = null);

/// <summary>
/// Opções de cada pergunta do diagnóstico, as mesmas do protótipo (prototipo/js/data.js, OPT).
/// A API as expõe para o app, que monta as telas a partir delas.
/// </summary>
public static class OpcoesDiagnostico
{
    public static IReadOnlyList<Opcao> Vinculo { get; } =
    [
        new("clt", "CLT"),
        new("servidor", "Servidor"),
        new("autonomo", "Autônomo"),
        new("informal", "Sem carteira"),
        new("empresario", "Empresário"),
    ];

    public static IReadOnlyList<Opcao> Dependentes { get; } =
    [
        new("0", "Nenhum"),
        new("1", "1"),
        new("2", "2"),
        new("3", "3 ou mais"),
    ];

    public static IReadOnlyList<Opcao> GastoGrande { get; } =
    [
        new("nao", "Não"),
        new("viagem", "Viagem"),
        new("casamento", "Casamento"),
        new("carro", "Carro"),
        new("outro", "Outro"),
    ];

    public static IReadOnlyList<Opcao> OutraDivida { get; } =
    [
        new("nao", "Não tenho outras dívidas"),
        new("informal", "Com parentes, amigos ou empréstimo informal", "Não aparecem no banco, mas pesam no mês"),
        new("carne", "Carnê ou crediário de loja", "Juros costumam vir embutidos nas parcelas"),
        new("atrasadas", "Contas atrasadas (luz, água, aluguel)", "Podem gerar multa e corte do serviço"),
    ];

    public static IReadOnlyList<Opcao> Investe { get; } =
    [
        new("nao", "Não invisto"),
        new("poupanca", "Só a poupança"),
        new("rf", "Renda fixa"),
        new("varios", "Vários tipos"),
    ];

    /// <summary>Objetivos; o detalhe é o prazo típico, que muda o plano.</summary>
    public static IReadOnlyList<Opcao> Objetivos { get; } =
    [
        new("sairdividas", "Sair das dívidas", "1 ano"),
        new("reserva", "Ter uma reserva", "1 ano"),
        new("imovel", "Comprar imóvel", "5 anos"),
        new("aposentadoria", "Aposentadoria", "30+ anos"),
        new("estudos", "Estudos", "2 anos"),
        new("carro", "Trocar de carro", "3 anos"),
    ];

    public static IReadOnlyList<Opcao> ReacaoQueda { get; } =
    [
        new("venderia", "Venderia tudo para não perder mais"),
        new("preocupado", "Esperaria recuperar, mas ficaria preocupado"),
        new("tranquilo", "Aproveitaria para investir mais"),
    ];

    public static IReadOnlyList<Opcao> Experiencia { get; } =
    [
        new("nunca", "Nunca"),
        new("pouco", "Um pouco"),
        new("sim", "Sim, com frequência"),
    ];
}
