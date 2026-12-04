using System.Globalization;

namespace PragFy.Domain;

/// <summary>O mês como o PragFy usa: o dia 1 dele, escrito "AAAA-MM" (2026-11) na API e no banco.</summary>
public static class Meses
{
    /// <summary>O dia 1 do mês da data.</summary>
    public static DateOnly Inicio(DateOnly data) => new(data.Year, data.Month, 1);

    /// <summary>"2026-11".</summary>
    public static string Texto(DateOnly mes) => mes.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>Lê "2026-11" como o dia 1 do mês; falso em outro formato.</summary>
    public static bool TentarLer(string? texto, out DateOnly inicio) =>
        DateOnly.TryParseExact(texto + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out inicio);
}
