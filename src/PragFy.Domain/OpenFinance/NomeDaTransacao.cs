namespace PragFy.Domain.OpenFinance;

/// <summary>
/// O nome que aparece na tela: só quem está do outro lado, sem o prefixo da operação que o banco põe antes
/// ("Compra no débito|VIELA BAR" → "VIELA BAR", "Parcela Paga | Empréstimo pessoal" → "Empréstimo pessoal").
/// O meio (Pix, débito, crédito) já aparece na seção e no ícone, então não se repete no nome.
/// </summary>
public static class NomeDaTransacao
{
    /// <summary>
    /// Prefixos conhecidos, pela chave normalizada (sem acentos, números e caixa). Com "|" (Nubank) qualquer prefixo sai;
    /// estes valem também com " - " ou sem separador ("COMPRA CARTAO DEBITO MERCADO EXEMPLO").
    /// O mais longo vem antes: "compra no debito via nupay" antes de "compra no debito".
    /// </summary>
    private static readonly string[] Prefixos =
    [
        "compra no debito via nupay", "compra no debito", "compra cartao debito", "compra debito", "compra no cartao de debito",
        "compra no credito", "compra cartao credito", "compra credito", "compra no cartao de credito", "compra no cartao",
        "transferencia enviada pelo pix", "transferencia recebida pelo pix", "transferencia enviada", "transferencia recebida",
        "reembolso recebido pelo pix", "pagamento efetuado", "pagamento de boleto efetuado", "parcela paga",
        "pix enviado", "pix recebido", "pix enviado para", "pix recebido de",
    ];

    public static string Exibir(string descricao, Direcao direcao)
    {
        // Pix e TED entre pessoas: o nome da pessoa, limpo (sem CPF mascarado nem o banco)
        if (TransferenciaEntrePessoas.NomeDaPessoa(descricao, direcao) is { } pessoa) return pessoa;

        var barra = descricao.IndexOf('|');
        if (barra >= 0)
            return Limpar(descricao[(barra + 1)..]) ?? descricao.Replace("|", " · ", StringComparison.Ordinal);

        var chave = NormalizacaoDescricao.Chave(descricao);
        var prefixo = Prefixos.Where(p => chave.StartsWith(p + " ", StringComparison.Ordinal)).MaxBy(p => p.Length);
        if (prefixo is null) return descricao;

        // " - " depois do prefixo: "Compra no débito - VIELA BAR"
        var traco = descricao.IndexOf(" - ", StringComparison.Ordinal);
        if (traco >= 0 && NormalizacaoDescricao.Chave(descricao[..traco]) == prefixo)
            return Limpar(descricao[(traco + 3)..]) ?? descricao;

        // Sem separador: pula as palavras do prefixo
        var palavras = descricao.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var aPular = prefixo.Split(' ').Length;
        return palavras.Length > aPular ? string.Join(' ', palavras[aPular..]) : descricao;
    }

    /// <summary>O nome depois do prefixo, até o próximo " - " (CPF mascarado, banco) e sem espaços nas pontas.</summary>
    private static string? Limpar(string resto)
    {
        var nome = resto.Split(" - ")[0].Trim(' ', '-', '|');
        return nome.Length < 2 ? null : nome;
    }
}
