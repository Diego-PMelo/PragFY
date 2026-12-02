using PragFy.Domain.Usuarios;

namespace PragFy.Domain.IA;

/// <summary>Última leitura do diagnóstico feita pela IA. O conteúdo fica protegido (fala da vida financeira do usuário).</summary>
public sealed class LeituraIA : IDadoDoUsuario
{
    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;
    public string ConteudoProtegido { get; private set; } = null!;
    public DateTimeOffset GeradaEm { get; private set; }

    private LeituraIA() { }

    public static LeituraIA Criar(string usuarioId, string conteudoProtegido, DateTimeOffset agora) =>
        new() { Id = Guid.CreateVersion7(), UsuarioId = usuarioId, ConteudoProtegido = conteudoProtegido, GeradaEm = agora };

    public void Trocar(string conteudoProtegido, DateTimeOffset agora)
    {
        ConteudoProtegido = conteudoProtegido;
        GeradaEm = agora;
    }
}

/// <summary>Economia sugerida pela IA e conferida pelo código. "Escolhida" entra no plano.</summary>
public sealed class EconomiaSugerida : IDadoDoUsuario
{
    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;
    public string CategoriaId { get; private set; } = null!;
    public string Titulo { get; private set; } = null!;
    public string Detalhe { get; private set; } = null!;
    public decimal ValorAtual { get; private set; }
    public decimal EconomiaMensal { get; private set; }
    public Dificuldade Dificuldade { get; private set; }
    public bool Escolhida { get; private set; }
    public DateTimeOffset GeradaEm { get; private set; }

    private EconomiaSugerida() { }

    public static EconomiaSugerida Criar(string usuarioId, EconomiaValidada e, bool escolhida, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(), UsuarioId = usuarioId, CategoriaId = e.CategoriaId, Titulo = e.Titulo, Detalhe = e.Detalhe,
        ValorAtual = e.ValorAtual, EconomiaMensal = e.EconomiaMensal, Dificuldade = e.Dificuldade, Escolhida = escolhida, GeradaEm = agora,
    };

    public void Escolher(bool escolhida) => Escolhida = escolhida;
}

public sealed class AnaliseMensal : IDadoDoUsuario
{
    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;

    /// <summary>Mês analisado, AAAA-MM.</summary>
    public string Mes { get; private set; } = null!;
    public string Titulo { get; private set; } = null!;
    public string Texto { get; private set; } = null!;
    public List<string> Mudancas { get; private set; } = [];
    public string ProximoMes { get; private set; } = null!;
    public DateTimeOffset GeradaEm { get; private set; }

    private AnaliseMensal() { }

    public static AnaliseMensal Criar(string usuarioId, string mes, AnaliseProposta a, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(), UsuarioId = usuarioId, Mes = mes, GeradaEm = agora,
        Titulo = ValidacaoIA.Cortar(a.Titulo, 120), Texto = ValidacaoIA.Cortar(a.Texto, 1500),
        Mudancas = a.Mudancas.Take(5).Select(m => ValidacaoIA.Cortar(m, 200)).ToList(), ProximoMes = ValidacaoIA.Cortar(a.ProximoMes, 300),
    };
}

/// <summary>Registro de cada chamada à IA, para saber o custo por usuário.</summary>
public sealed class UsoIA : IDadoDoUsuario
{
    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;
    public string Tarefa { get; private set; } = null!;
    public string Modelo { get; private set; } = null!;
    public long TokensEntrada { get; private set; }
    public long TokensSaida { get; private set; }
    public long TokensCacheLidos { get; private set; }
    public long TokensCacheCriados { get; private set; }
    public bool EmLote { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    private UsoIA() { }

    public static UsoIA Registrar(string usuarioId, string tarefa, UsoDaChamada u, DateTimeOffset agora, bool emLote = false) => new()
    {
        Id = Guid.CreateVersion7(), UsuarioId = usuarioId, Tarefa = tarefa, Modelo = u.Modelo, TokensEntrada = u.TokensEntrada,
        TokensSaida = u.TokensSaida, TokensCacheLidos = u.TokensCacheLidos, TokensCacheCriados = u.TokensCacheCriados, EmLote = emLote, CriadoEm = agora,
    };
}

/// <summary>Lote de análises mensais enviado à Batch API (de todos os usuários).</summary>
public sealed class LoteAnalises
{
    public Guid Id { get; private set; }
    public string LoteIdExterno { get; private set; } = null!;
    public string Mes { get; private set; } = null!;
    public bool Concluido { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset? ConcluidoEm { get; private set; }

    private LoteAnalises() { }

    public static LoteAnalises Criar(string loteIdExterno, string mes, DateTimeOffset agora) =>
        new() { Id = Guid.CreateVersion7(), LoteIdExterno = loteIdExterno, Mes = mes, CriadoEm = agora };

    public void Concluir(DateTimeOffset agora)
    {
        Concluido = true;
        ConcluidoEm = agora;
    }
}

/// <summary>Preço por milhão de tokens, para estimar o custo (configurável).</summary>
public sealed record PrecoModelo(decimal Entrada, decimal Saida, decimal CacheLido, decimal CacheCriado)
{
    /// <summary>Claude Opus 5.5: US$ 4 entrada, US$ 20 saída, US$ 0,20 cache lido, 1,25× a entrada para criar cache.</summary>
    public static readonly PrecoModelo Opus55 = new(4m, 20m, 0.20m, 5m);

    public decimal CustoEmDolares(long entrada, long saida, long cacheLido, long cacheCriado, bool emLote) =>
        decimal.Round((entrada * Entrada + saida * Saida + cacheLido * CacheLido + cacheCriado * CacheCriado) / 1_000_000m * (emLote ? 0.5m : 1m), 4);
}
