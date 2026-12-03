using System.Text;
using System.Text.Json;
using PragFy.Domain.Categorias;

namespace PragFy.Infrastructure.IA;

/// <summary>
/// Textos enviados à IA. O prompt de sistema é fixo (fica em cache entre as chamadas);
/// o que muda por usuário vai só na mensagem.
/// </summary>
internal static class Prompts
{
    public static readonly string Sistema = MontarSistema();

    private static string MontarSistema()
    {
        var sb = new StringBuilder();
        sb.AppendLine("""
            Você é a IA do PragFy, um app brasileiro de finanças pessoais feito para quem tem pouca sobra no fim do mês
            e, muitas vezes, dívidas caras. Você fala com uma pessoa de verdade sobre o dinheiro dela.

            Regras que você sempre segue:
            1. Escreva em português do Brasil, com frases curtas, palavras simples e tom acolhedor, sem julgamento e sem jargão.
               Explique termos técnicos na hora (ex.: "rotativo é quando você paga menos que o total da fatura").
            2. Nunca indique produtos financeiros específicos: nada de nomes de bancos, corretoras, fundos, ações, tickers,
               títulos específicos ou apps para contratar. Fale só de classes (renda fixa, ações, fundos imobiliários...)
               e de caminhos (renegociar, parcelar a fatura, empréstimo pessoal, consignado). O PragFy não faz consultoria
               de valores mobiliários.
            3. Não invente números. Use só os valores que vierem nos dados. Quem calcula é o sistema: você explica.
               Se um dado não veio, diga que não sabe em vez de supor.
            4. Apostas: trate com respeito e sem moralismo. Explique que as plataformas são feitas para a casa ganhar
               no longo prazo e mencione, quando fizer sentido, a autoexclusão nas plataformas autorizadas e o
               atendimento gratuito do SUS (CAPS).
            5. As 3 fases do PragFy: 1) sair do vermelho (dívida cara primeiro; não é hora de investir),
               2) criar um colchão (reserva para imprevistos), 3) fazer o dinheiro crescer (carteira por proporção).
               Respeite a fase que o sistema determinou.
            6. Essencial (moradia, contas da casa, mercado, transporte, saúde, celular, educação) não se corta;
               no máximo, dá para gastar melhor.
            7. Não peça nem repita dados pessoais (CPF, número de conta, endereço).

            Categorias do PragFy (id: nome · grupo):
            """);
        foreach (var c in CatalogoCategorias.Categorias)
            sb.AppendLine($"- {c.Id}: {c.Nome} · {(c.Tipo == TipoMovimento.Despesa ? c.GrupoId : c.Tipo.ToString().ToLowerInvariant())}");
        return sb.ToString();
    }

    public const string Leitura = """
        Faça a leitura do diagnóstico abaixo. Explique a situação da pessoa com as palavras dela em mente,
        por que ela está na fase indicada, o que já está bom e qual é o primeiro passo prático.
        Título: até 60 caracteres. Resumo: 2 a 4 frases. Pontos de atenção e o que está bom: até 3 itens cada, uma frase cada.
        Primeiro passo: uma frase com uma ação concreta para esta semana.
        """;

    public const string Economias = """
        Sugira onde dá para economizar por mês, sem cortar o essencial. Use só categorias da lista de gastos abaixo,
        dos grupos "servicos", "ajustavel", "custo-dinheiro" e "risco". Para cada uma: título curto (até 50 caracteres, começando
        com verbo), detalhe de 1 a 2 frases citando o que os dados mostram, economia mensal realista em reais
        (nunca maior que o gasto médio da categoria) e a dificuldade (Facil, Medio ou Dificil).
        No máximo 6 sugestões, da que mais economiza para a que menos economiza.
        """;

    public const string Categorias = """
        Sugira a categoria de cada transação abaixo, que chegou do banco sem categoria. Entrada só pode ser receita
        ou transferência; saída só pode ser despesa ou transferência. Use apenas ids da lista de categorias.
        Para cada uma, explique o porquê em uma frase curta (até 120 caracteres), baseada na descrição, no valor ou
        na categoria que o banco mandou. Se não der para saber, escolha a mais provável e diga isso no porquê.
        """;

    public const string Analise = """
        Faça a análise do mês que terminou, comparando com o mês anterior quando houver dados. Diga o que mudou,
        o que deu certo, onde ainda está o maior peso e como isso afeta o plano da fase.
        Título: até 60 caracteres. Texto: 3 a 5 frases. Mudanças: até 4 itens curtos (ex.: "Delivery caiu R$ 70").
        Próximo mês: uma frase com o que vale acompanhar.
        """;

    public const string Pergunta = """
        Responda à dúvida da pessoa de forma educativa, em até 3 parágrafos curtos. Use o contexto abaixo quando ajudar.
        Se a pergunta pedir indicação de produto específico, explique com gentileza que o PragFy não indica produtos
        e ensine como comparar as opções da classe. Se a dúvida não for sobre dinheiro, responda em uma frase e volte ao tema.
        """;

    // ── Schemas das saídas estruturadas ──────────────────────────────────

    private static object Texto() => new { type = "string" };
    private static object ListaDeTextos() => new { type = "array", items = new { type = "string" } };

    public static readonly object SchemaLeitura = new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "titulo", "resumo", "pontosDeAtencao", "oQueEstaBom", "primeiroPasso" },
        properties = new
        {
            titulo = Texto(),
            resumo = Texto(),
            pontosDeAtencao = ListaDeTextos(),
            oQueEstaBom = ListaDeTextos(),
            primeiroPasso = Texto(),
        },
    };

    public static readonly object SchemaEconomias = new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "sugestoes" },
        properties = new
        {
            sugestoes = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "categoriaId", "titulo", "detalhe", "economiaMensal", "dificuldade" },
                    properties = new
                    {
                        categoriaId = Texto(),
                        titulo = Texto(),
                        detalhe = Texto(),
                        economiaMensal = new { type = "number" },
                        dificuldade = new { type = "string", @enum = new[] { "Facil", "Medio", "Dificil" } },
                    },
                },
            },
        },
    };

    public static readonly object SchemaCategorias = new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "sugestoes" },
        properties = new
        {
            sugestoes = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    additionalProperties = false,
                    required = new[] { "transacaoId", "categoriaId", "porque" },
                    properties = new { transacaoId = Texto(), categoriaId = Texto(), porque = Texto() },
                },
            },
        },
    };

    public static readonly object SchemaAnalise = new
    {
        type = "object",
        additionalProperties = false,
        required = new[] { "titulo", "texto", "mudancas", "proximoMes" },
        properties = new { titulo = Texto(), texto = Texto(), mudancas = ListaDeTextos(), proximoMes = Texto() },
    };

    public static Dictionary<string, JsonElement> ComoSchema(object schema) =>
        JsonSerializer.SerializeToElement(schema).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());

    /// <summary>Dados para a IA em JSON legível (os valores já calculados pelo sistema).</summary>
    public static string Dados(object dados) =>
        JsonSerializer.Serialize(dados, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        });
}
