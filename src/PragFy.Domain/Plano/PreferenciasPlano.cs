using PragFy.Domain.Usuarios;

namespace PragFy.Domain.Plano;

/// <summary>Escolhas do usuário no plano de dívidas. Uma por usuário.</summary>
public sealed class PreferenciasPlano : DadoDoUsuario
{
    public EstrategiaQuitacao Estrategia { get; private set; } = EstrategiaQuitacao.MaiorJuros;

    /// <summary>Usar um extra (como a 1ª parcela do 13º) no primeiro mês do plano.</summary>
    public bool UsarExtra { get; private set; }
    public decimal? ValorExtra { get; private set; }

    /// <summary>Quanto o usuário decidiu pagar por mês nas dívidas. Nulo = o PragFy calcula.</summary>
    public decimal? PagamentoMensal { get; private set; }

    private PreferenciasPlano() { }

    private PreferenciasPlano(string usuarioId) : base(usuarioId) { }

    public static PreferenciasPlano Padrao(string usuarioId) => new(usuarioId);

    public void Atualizar(EstrategiaQuitacao estrategia, bool usarExtra, decimal? valorExtra, decimal? pagamentoMensal)
    {
        if (valorExtra is < 0 || pagamentoMensal is < 0)
            throw new ArgumentException("Valores não podem ser negativos.");
        Estrategia = estrategia;
        UsarExtra = usarExtra;
        ValorExtra = valorExtra;
        PagamentoMensal = pagamentoMensal;
    }
}
