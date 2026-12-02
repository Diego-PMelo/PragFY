using PragFy.Domain.Plano;

namespace PragFy.Api.Tests;

/// <summary>Referência de juros fixa (medianas do Bacen de 11 a 17/11/2026), sem rede.</summary>
internal sealed class JurosFalsos : IJurosDeMercado
{
    public static readonly ReferenciaJuros Referencia = new(new DateOnly(2026, 11, 11), new DateOnly(2026, 11, 17),
        new Dictionary<ModalidadeCredito, TaxasModalidade>
        {
            [ModalidadeCredito.CartaoRotativo] = new(0.1511m, [new("BCO HORIZONTE S.A.", 0.14m)]),
            [ModalidadeCredito.CartaoParcelado] = new(0.0861m, []),
            [ModalidadeCredito.ChequeEspecial] = new(0.0812m, []),
            [ModalidadeCredito.PessoalNaoConsignado] = new(0.0581m, []),
            [ModalidadeCredito.ConsignadoPrivado] = new(0.0336m, []),
        });

    public Task<ReferenciaJuros?> ObterAsync(CancellationToken ct) => Task.FromResult<ReferenciaJuros?>(Referencia);
}
