using System.Globalization;
using System.Text.RegularExpressions;
using PragFy.Domain.Categorias;

namespace PragFy.Domain.OpenFinance;

/// <summary>
/// Reconhece Pix e transferências entre pessoas pela descrição do banco
/// ("Transferência enviada pelo Pix|Fulano de Tal", "PIX RECEBIDO FULANO DE TAL").
/// O nome só conta como pessoa quando não tem cara de empresa (LTDA, S.A., "Pagamentos", "Brasil"...).
/// </summary>
public static partial class TransferenciaEntrePessoas
{
    // Do mais longo para o mais curto: "transferencia enviada pelo pix" antes de "transferencia enviada"
    private static readonly string[] Enviadas =
    [
        "transferencia enviada pelo pix", "transferencia pix enviada", "pix enviado para", "pix enviado", "pix transf",
        "transferencia enviada", "transf enviada", "ted enviada", "doc enviado",
    ];

    private static readonly string[] Recebidas =
    [
        "transferencia recebida pelo pix", "transferencia pix recebida", "pix recebido de", "pix recebido",
        "transferencia recebida", "transf recebida", "ted recebida", "doc recebido",
    ];

    /// <summary>Palavras que só aparecem em nome de empresa ou de instituição.</summary>
    private static readonly HashSet<string> DeEmpresa =
    [
        "ltda", "sa", "me", "epp", "eireli", "mei", "cia", "companhia", "s/a",
        "instituicao", "pagamento", "pagamentos", "tecnologia", "tecnologias", "comercio", "comercial", "industria",
        "servicos", "servico", "brasil", "brasileira", "digital", "digitais", "negocios", "facilitadora", "marketplace",
        "pix", "banco", "bank", "loja", "lojas", "operador", "registro", "secr", "secretaria", "receita", "federal",
        "grupo", "distribuidora", "distribuicao", "holding", "associacao", "fundacao", "igreja", "condominio",
        "residencial", "clinica", "farmacia", "posto", "mercado", "supermercado", "restaurante", "empreendimentos",
        "participacoes", "solucoes", "sistemas", "consultoria", "administradora", "seguros", "seguradora",
        "investimentos", "financeira", "credito", "cooperativa", "sicredi", "sicoob", "nubank", "itau", "bradesco",
        "caixa", "santander", "pagseguro", "pagbank", "picpay", "mercadopago", "stone", "cielo", "getnet", "rede",
        "importacao", "exportacao", "transportes", "logistica", "editora", "educacional", "escola", "colegio",
        "universidade", "faculdade", "hospital", "laboratorio", "imobiliaria", "construtora", "engenharia",
        "auto", "pecas", "store", "shop", "online", "games", "studio", "estudio", "academia", "pet", "hotel",
    ];

    private static readonly HashSet<string> Conectivos = ["da", "de", "do", "das", "dos", "e"];

    /// <summary>
    /// Nome da pessoa do outro lado, quando a descrição é uma transferência entre pessoas no sentido da transação.
    /// </summary>
    public static string? NomeDaPessoa(string descricao, Direcao direcao)
    {
        var prefixos = direcao == Direcao.Saida ? Enviadas : Recebidas;
        string? nome = null;

        var barra = descricao.IndexOf('|');
        if (barra >= 0)
        {
            // Nubank: "Transferência enviada pelo Pix|Nome da Pessoa"
            var chavePrefixo = NormalizacaoDescricao.Chave(descricao[..barra]);
            if (prefixos.Contains(chavePrefixo))
                nome = descricao[(barra + 1)..];
        }
        else
        {
            // Outros bancos: "PIX RECEBIDO FULANO DE TAL 21/11"
            var chave = NormalizacaoDescricao.Chave(descricao);
            var prefixo = prefixos.FirstOrDefault(p => chave.StartsWith(p + " ", StringComparison.Ordinal));
            if (prefixo is not null)
            {
                var palavras = descricao.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var aPular = prefixo.Split(' ').Length;
                nome = palavras.Length > aPular ? string.Join(' ', palavras[aPular..]) : null;
            }
        }

        return nome is null ? null : Limpar(nome);
    }

    /// <summary>Categoria automática de uma transferência entre pessoas, ou nulo se não for uma.</summary>
    public static string? Categoria(string descricao, Direcao direcao) =>
        NomeDaPessoa(descricao, direcao) is null ? null : direcao == Direcao.Saida ? CatalogoCategorias.ParaPessoas : CatalogoCategorias.DePessoas;

    /// <summary>"Transferência para Fulano de Tal" / "Transferência de Fulano de Tal", ou nulo se não for entre pessoas.</summary>
    public static string? Descrever(string descricao, Direcao direcao) =>
        NomeDaPessoa(descricao, direcao) is { } nome
            ? (direcao == Direcao.Saida ? "Transferência para " : "Transferência de ") + nome
            : null;

    private static string? Limpar(string bruto)
    {
        // Só o nome: corta o que vem depois de " - " (CPF mascarado, banco) e os números do MEI ("12345678 FULANO")
        var nome = bruto.Split(" - ")[0];
        nome = SoLetras().Replace(nome, " ");
        nome = Espacos().Replace(nome, " ").Trim();

        var palavras = NormalizacaoDescricao.Chave(nome).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (palavras.Length is < 2 or > 8) return null;
        if (palavras.Any(DeEmpresa.Contains)) return null;
        // "S A" no fim é sociedade anônima; uma letra solta no meio é inicial ("Maria A Souza")
        if (palavras[^1].Length == 1) return null;

        return Capitalizar(nome);
    }

    /// <summary>
    /// "PEDRO HENRIQUE DA COSTA" e "Pedro Henrique Da Costa" → "Pedro Henrique da Costa".
    /// Nome que já veio com minúsculas mantém o jeito dele; só os conectivos são padronizados.
    /// </summary>
    private static string Capitalizar(string nome)
    {
        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        var palavras = (nome.Any(char.IsLower) ? nome : nome.ToLower(cultura)).Split(' ');
        for (var i = 0; i < palavras.Length; i++)
            palavras[i] = i > 0 && Conectivos.Contains(palavras[i].ToLower(cultura))
                ? palavras[i].ToLower(cultura)
                : char.ToUpper(palavras[i][0], cultura) + palavras[i][1..];
        return string.Join(' ', palavras);
    }

    [GeneratedRegex(@"[^\p{L}' ]")]
    private static partial Regex SoLetras();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();
}
