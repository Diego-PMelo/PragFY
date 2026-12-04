namespace PragFy.Domain;

/// <summary>O PragFy conta os dias pelo horário de Brasília: o "hoje" do usuário, não o do servidor.</summary>
public static class Brasilia
{
    public static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>A data em Brasília de um instante.</summary>
    public static DateOnly Data(DateTimeOffset instante) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, Fuso).DateTime);

    /// <summary>Hoje em Brasília.</summary>
    public static DateOnly Hoje(this TimeProvider relogio) => Data(relogio.GetUtcNow());
}
