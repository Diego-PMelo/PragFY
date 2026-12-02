namespace PragFy.Domain.Fases;

/// <summary>
/// As 3 fases do PragFy. O plano mostrado ao usuário depende da fase em que ele está.
/// </summary>
public enum Fase
{
    /// <summary>Tem dívidas caras: o plano é quitar, e não é hora de investir.</summary>
    SairDoVermelho = 1,

    /// <summary>Sem dívidas caras, mas sem reserva: o plano é montar o colchão em metas.</summary>
    CriarUmColchao = 2,

    /// <summary>Tem sobra e reserva: o plano mostra a proporção da carteira por classe.</summary>
    FazerODinheiroCrescer = 3,
}
