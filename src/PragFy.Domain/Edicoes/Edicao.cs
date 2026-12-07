namespace PragFy.Domain.Edicoes;

/// <summary>
/// Edição do PragFy em execução (docs/decisoes.md #1). O mesmo código serve às duas;
/// o que muda é a configuração, as feature flags e as implementações atrás de interfaces.
/// </summary>
public enum Edicao
{
    /// <summary>Uso próprio: um usuário, Meu Pluggy, sem cadastro aberto.</summary>
    Pessoal = 1,

    /// <summary>Vendável: cadastro aberto, Open Finance pela Belvo (widget no app e webhooks), publicada no Azure.</summary>
    Comercial = 2,
}
