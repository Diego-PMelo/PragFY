using System.Security.Cryptography;
using System.Text.RegularExpressions;
using PragFy.Domain.Usuarios;

namespace PragFy.Domain.Categorias;

/// <summary>
/// Uma categoria que o usuário criou pelo "+" na tela de categorias, com nome, ícone e cor. Só existe para ele.
/// O id carrega o grupo (<c>u.ajustavel.k3f9q2</c>), então as regras do domínio (destino, tipo, se combina com o sentido)
/// funcionam sem consultar o banco: o nome, o ícone e a cor só servem para mostrar.
/// </summary>
public sealed partial class CategoriaDoUsuario : IDadoDoUsuario
{
    public const string Prefixo = "u.";

    /// <summary>Grupo das receitas criadas pelo usuário (as receitas do catálogo não têm grupo).</summary>
    public const string GrupoReceita = "receita";

    /// <summary>Os grupos que aceitam categoria nova: um por seção da tela. As transferências não aceitam.</summary>
    public static readonly IReadOnlySet<string> GruposPermitidos = new HashSet<string>
    {
        CatalogoCategorias.Essencial, CatalogoCategorias.Servicos, CatalogoCategorias.Transacoes, CatalogoCategorias.Ajustavel,
        CatalogoCategorias.Divida, GrupoReceita,
    };

    public const int NomeMinimo = 2;
    public const int NomeMaximo = 40;

    public string Id { get; private set; } = null!;
    public string UsuarioId { get; private set; } = null!;
    public string Nome { get; private set; } = null!;
    public string GrupoId { get; private set; } = null!;

    /// <summary>Cor em hexadecimal (#rrggbb).</summary>
    public string Cor { get; private set; } = null!;

    /// <summary>Ícone do Ionicons, com o prefixo "io:" (as do catálogo usam o nome do Bootstrap Icons).</summary>
    public string Icone { get; private set; } = null!;

    public int Ordem { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }

    private CategoriaDoUsuario() { }

    public static CategoriaDoUsuario Criar(string usuarioId, string nome, string grupoId, string cor, string icone, int ordem, DateTimeOffset agora)
    {
        if (!GruposPermitidos.Contains(grupoId)) throw new ArgumentException("Esse grupo não aceita categoria nova.", nameof(grupoId));
        var c = new CategoriaDoUsuario { Id = NovoId(grupoId), UsuarioId = usuarioId, GrupoId = grupoId, Ordem = ordem, CriadaEm = agora };
        c.Editar(nome, cor, icone);
        return c;
    }

    public void Editar(string nome, string cor, string icone)
    {
        Nome = nome.Trim();
        Cor = cor.Trim().ToLowerInvariant();
        Icone = icone.Trim();
    }

    /// <summary>Os erros de nome, cor e ícone, por campo. Vazio quando está tudo certo.</summary>
    public static Dictionary<string, string[]> Validar(string? nome, string? cor, string? icone)
    {
        var erros = new Dictionary<string, string[]>();
        var n = nome?.Trim() ?? "";
        if (n.Length < NomeMinimo || n.Length > NomeMaximo) erros["nome"] = [$"O nome precisa ter de {NomeMinimo} a {NomeMaximo} letras."];
        if (cor is null || !CorHex().IsMatch(cor.Trim())) erros["cor"] = ["Escolha uma cor da lista."];
        if (icone is null || !IconeValido().IsMatch(icone.Trim())) erros["icone"] = ["Escolha um ícone da lista."];
        return erros;
    }

    /// <summary>A categoria, como as do catálogo, para as regras do domínio. Nulo se o id não é de categoria do usuário.</summary>
    public static Categoria? DoId(string id)
    {
        var partes = id.Split('.');
        if (partes.Length != 3 || partes[0] + "." != Prefixo || !GruposPermitidos.Contains(partes[1])) return null;
        var receita = partes[1] == GrupoReceita;
        return new Categoria
        {
            Id = id, Nome = "Categoria própria", Tipo = receita ? TipoMovimento.Receita : TipoMovimento.Despesa,
            GrupoId = receita ? null : partes[1], Cor = "#94a3b8", Icone = "io:pricetag-outline",
        };
    }

    public static bool EhDoUsuario(string? id) => id is not null && id.StartsWith(Prefixo, StringComparison.Ordinal);

    private static string NovoId(string grupoId) =>
        $"{Prefixo}{grupoId}.{RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz0123456789", 6)}";

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex CorHex();

    [GeneratedRegex("^io:[a-z0-9-]{2,40}$")]
    private static partial Regex IconeValido();
}
