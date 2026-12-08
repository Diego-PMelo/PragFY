using PragFy.Domain.Usuarios;

namespace PragFy.Domain.OpenFinance;

/// <summary>
/// As credenciais do Meu Pluggy de uma conta (o Client ID e o Client Secret da aplicação dela no dashboard.pluggy.ai).
/// Cada conta lê só os bancos que conectou no próprio Meu Pluggy. O secret fica criptografado, ligado ao usuário.
/// </summary>
public sealed class CredencialPluggy : DadoDoUsuario
{
    public string ClientId { get; private set; } = null!;
    public string SecretProtegido { get; private set; } = null!;
    public DateTimeOffset AtualizadaEm { get; private set; }

    private CredencialPluggy() { }

    private CredencialPluggy(string usuarioId) : base(usuarioId) { }

    public static CredencialPluggy Criar(string usuarioId, string clientId, string secretProtegido, DateTimeOffset agora)
    {
        var c = new CredencialPluggy(usuarioId);
        c.Trocar(clientId, secretProtegido, agora);
        return c;
    }

    public void Trocar(string clientId, string secretProtegido, DateTimeOffset agora)
    {
        ClientId = clientId;
        SecretProtegido = secretProtegido;
        AtualizadaEm = agora;
    }
}

/// <summary>Um banco conectado. Na edição Pessoal, um item do Meu Pluggy cadastrado pelo usuário.</summary>
public sealed class Conexao : DadoDoUsuario
{
    public const string OrigemMeuPluggy = "meu-pluggy";
    public const string OrigemPluggyConnect = "pluggy-connect";

    public string ItemId { get; private set; } = null!;
    public string Origem { get; private set; } = null!;
    public string Banco { get; private set; } = null!;
    public string? CorBanco { get; private set; }
    public string Status { get; private set; } = null!;
    public string? StatusExecucao { get; private set; }
    public DateTimeOffset? AtualizadoNoBancoEm { get; private set; }
    public DateTimeOffset? AutorizacaoExpiraEm { get; private set; }
    public DateTimeOffset? SincronizadoEm { get; private set; }
    public string? ErroSincronizacao { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    private Conexao() { }

    private Conexao(string usuarioId) : base(usuarioId) { }

    public static Conexao Criar(string usuarioId, ItemExterno item, string origem, DateTimeOffset agora)
    {
        var c = new Conexao(usuarioId) { ItemId = item.Id, Origem = origem, CriadoEm = agora };
        c.AtualizarItem(item);
        return c;
    }

    /// <summary>
    /// A mesma conexão passa a ser lida por outro item, com as mesmas contas (o Meu Pluggy cria um item novo a cada
    /// autorização, inclusive na renovação anual). Contas, transações e categorias continuam onde estão.
    /// </summary>
    public void TrocarItem(ItemExterno item)
    {
        ItemId = item.Id;
        ErroSincronizacao = null;
        AtualizarItem(item);
    }

    public void AtualizarItem(ItemExterno item)
    {
        Banco = item.Banco;
        CorBanco = item.CorBanco;
        Status = item.Status;
        StatusExecucao = item.StatusExecucao;
        AtualizadoNoBancoEm = item.AtualizadoNoBancoEm;
        AutorizacaoExpiraEm = item.AutorizacaoExpiraEm;
    }

    public void MarcarSincronizada(DateTimeOffset agora)
    {
        SincronizadoEm = agora;
        ErroSincronizacao = null;
    }

    /// <summary>
    /// Versão dos dados que o PragFy guarda das transações. Quando passa a guardar algo novo (o meio de pagamento, por exemplo),
    /// a próxima sincronização busca de novo todo o período para preencher as antigas.
    /// </summary>
    public int VersaoDosDados { get; private set; }

    public void AtualizarVersaoDosDados(int versao) => VersaoDosDados = versao;

    public void MarcarErro(string erro) => ErroSincronizacao = erro.Length > 500 ? erro[..500] : erro;

    /// <summary>Autorização vence em até <paramref name="dias"/> dias (ou já venceu).</summary>
    public bool AutorizacaoVencendo(DateTimeOffset agora, int dias = 30) =>
        AutorizacaoExpiraEm is { } expira && expira - agora <= TimeSpan.FromDays(dias);
}

/// <summary>
/// O que vem de uma conexão com um id do banco (conta, investimento, dívida): a sincronização atualiza pelo id externo
/// e cria o que é novo (ver <c>SincronizadorOpenFinance</c>).
/// </summary>
public abstract class DadoDaConexao<TExterno> : DadoDoUsuario
{
    public Guid ConexaoId { get; private set; }
    public string IdExterno { get; private set; } = null!;

    /// <summary>Para o EF Core.</summary>
    protected DadoDaConexao() { }

    protected DadoDaConexao(Conexao conexao, string idExterno) : base(conexao.UsuarioId) => (ConexaoId, IdExterno) = (conexao.Id, idExterno);

    /// <summary>Traz os dados novos do banco.</summary>
    public abstract void Atualizar(TExterno externo, DateTimeOffset agora);
}

public sealed class Conta : DadoDaConexao<ContaExterna>
{
    public TipoConta Tipo { get; private set; }
    public string Nome { get; private set; } = null!;
    public string? Numero { get; private set; }
    public decimal Saldo { get; private set; }
    public decimal? LimiteCredito { get; private set; }
    public decimal? ChequeEspecialUsado { get; private set; }

    /// <summary>Cartão: quando a fatura aberta fecha e vence. Do banco ou estimado pelas faturas fechadas.</summary>
    public DateOnly? FechamentoFatura { get; private set; }
    public DateOnly? VencimentoFatura { get; private set; }

    /// <summary>O fechamento foi estimado pelas faturas fechadas, porque o banco não informou.</summary>
    public bool FechamentoEstimado { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    private Conta() { }

    private Conta(Conexao conexao, ContaExterna e, DateTimeOffset agora) : base(conexao, e.Id) => Atualizar(e, agora);

    public static Conta Criar(Conexao conexao, ContaExterna externa, DateTimeOffset agora) => new(conexao, externa, agora);

    public override void Atualizar(ContaExterna e, DateTimeOffset agora)
    {
        Tipo = e.Tipo;
        Nome = e.Nome;
        Numero = e.Numero;
        Saldo = e.Saldo;
        LimiteCredito = e.LimiteCredito;
        ChequeEspecialUsado = e.ChequeEspecialUsado;
        FechamentoFatura = e.FechamentoFatura;
        VencimentoFatura = e.VencimentoFatura;
        FechamentoEstimado = false;
        AtualizadaEm = agora;
    }

    /// <summary>Sem o fechamento do banco, usa a estimativa pelas faturas fechadas.</summary>
    public void EstimarCicloDaFatura(DateOnly? fechamento, DateOnly? vencimento)
    {
        if (FechamentoFatura is not null || fechamento is null) return;
        FechamentoFatura = fechamento;
        VencimentoFatura = vencimento;
        FechamentoEstimado = true;
    }
}

/// <summary>De onde veio a categoria de uma transação.</summary>
public enum OrigemCategoria
{
    /// <summary>Automática: pela categoria do agregador ou pela descrição (regras do PragFy).</summary>
    Agregador = 1,

    /// <summary>Regra "lembrar para as próximas" do usuário.</summary>
    Regra = 2,

    /// <summary>Escolhida pelo usuário.</summary>
    Usuario = 3,
}

public sealed class Transacao : DadoDoUsuario
{
    public Guid ContaId { get; private set; }
    public string IdExterno { get; private set; } = null!;
    public DateOnly Data { get; private set; }
    public string Descricao { get; private set; } = null!;
    public string? DescricaoOriginal { get; private set; }
    public decimal Valor { get; private set; }
    public Direcao Direcao { get; private set; }
    public bool Confirmada { get; private set; }

    /// <summary>Categoria original do agregador, guardada para ajustar o mapeamento.</summary>
    public string? CategoriaAgregador { get; private set; }
    public string? CategoriaAgregadorId { get; private set; }

    /// <summary>Como o banco diz que foi feita: PIX, TED, BOLETO... Nulo quando não diz (ver <see cref="Meio"/>).</summary>
    public string? MeioDePagamento { get; private set; }

    /// <summary>Quem está do outro lado, como o banco informa. Nulo quando não informa (ver <see cref="ContraparteParaExibir"/>).</summary>
    public string? Contraparte { get; private set; }

    /// <summary>
    /// Pix, TED ou débito: pelo que o banco informa ou, quando ele não diz (nulo ou "OTHER", como o Nubank na compra no débito),
    /// pela descrição.
    /// </summary>
    public string? Meio => MeioDePagamento is TransferenciaEntrePessoas.Pix or TransferenciaEntrePessoas.Ted or TransferenciaEntrePessoas.Debito
        ? MeioDePagamento
        : TransferenciaEntrePessoas.MeioPelaDescricao(DescricaoDoBanco, Direcao) ?? MeioDePagamento;

    /// <summary>Lançamento do cartão de crédito: ainda não saiu da conta, é dívida até a fatura ser paga.</summary>
    public bool NoCartao { get; private set; }

    /// <summary>Pessoa ou empresa do outro lado de um Pix ou TED.</summary>
    public string? ContraparteParaExibir => Contraparte ?? TransferenciaEntrePessoas.Contraparte(DescricaoDoBanco, Direcao);

    /// <summary>Junta as variações do nome ("64 385 096 FULANO" e "Fulano") para somar no extrato.</summary>
    public string? ChaveContraparte => ContraparteParaExibir is { } c ? NormalizacaoDescricao.Chave(c) : null;

    /// <summary>O serviço online reconhecido pela descrição (iFood, Uber, Netflix...). Junta as compras no extrato.</summary>
    public string? Servico => Categorias.Servicos.Reconhecer(DescricaoDoBanco)?.Nome;

    public string? CategoriaId { get; private set; }
    public OrigemCategoria? OrigemCategoria { get; private set; }

    /// <summary>Sugestão da IA para uma pendente. O usuário confirma; nunca vira categoria sozinha.</summary>
    public string? SugestaoCategoriaId { get; private set; }
    public string? SugestaoPorque { get; private set; }

    public void Sugerir(string categoriaId, string porque) => (SugestaoCategoriaId, SugestaoPorque) = (categoriaId, porque);

    /// <summary>
    /// Lançamento com data futura, como as próximas parcelas de uma compra no cartão, que o banco já lista.
    /// Aparece no extrato, mas só entra no Entrou/Saiu quando chegar o dia.
    /// </summary>
    public bool Prevista(DateOnly? hoje) => hoje is { } h && Data > h;

    /// <summary>Sem categoria: aparece em "A classificar".</summary>
    public bool Pendente => CategoriaId is null;

    /// <summary>Marcada pelo usuário como "só desta vez": fica fora do mês típico do plano.</summary>
    public bool SoDestaVez { get; private set; }

    public void MarcarSoDestaVez(bool valor) => SoDestaVez = valor;

    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    private Transacao() { }

    private Transacao(string usuarioId) : base(usuarioId) { }

    public static Transacao Criar(Conta conta, TransacaoExterna e, DateTimeOffset agora)
    {
        var t = new Transacao(conta.UsuarioId) { ContaId = conta.Id, IdExterno = e.Id, CriadaEm = agora, NoCartao = conta.Tipo == TipoConta.Cartao };
        t.Atualizar(e, agora);
        return t;
    }

    public void Atualizar(TransacaoExterna e, DateTimeOffset agora)
    {
        Data = e.Data;
        Descricao = e.Descricao;
        DescricaoOriginal = e.DescricaoOriginal;
        Valor = e.Valor;
        Direcao = e.Direcao;
        Confirmada = e.Confirmada;
        CategoriaAgregador = e.CategoriaAgregador;
        CategoriaAgregadorId = e.CategoriaAgregadorId;
        MeioDePagamento = e.MeioDePagamento ?? MeioDePagamento;
        Contraparte = e.Contraparte ?? Contraparte;
        ChaveDescricao = NormalizacaoDescricao.Chave(DescricaoDoBanco);
        AtualizadaEm = agora;
    }

    /// <summary>
    /// Descrição para a tela: só o nome, sem o prefixo da operação ("Compra no débito|VIELA BAR" → "VIELA BAR",
    /// e no Pix o nome de quem está do outro lado). Ver <see cref="NomeDaTransacao"/>.
    /// </summary>
    public string DescricaoParaExibir =>
        TransferenciaEntrePessoas.NomeDaPessoa(DescricaoDoBanco, Direcao)
        ?? NomeDaTransacao.Exibir(Descricao, Direcao);

    /// <summary>A descrição como o banco escreveu: a original, quando o agregador também manda uma tratada.</summary>
    public string DescricaoDoBanco => DescricaoOriginal ?? Descricao;

    /// <summary>Descrição normalizada, usada nas regras "lembrar para as próximas".</summary>
    public string ChaveDescricao { get; private set; } = null!;

    /// <summary>
    /// Aplica a categoria do categorizador, sem sobrescrever o que o usuário decidiu.
    /// </summary>
    public void AplicarCategoriaAutomatica(string? categoriaId, OrigemCategoria? origem)
    {
        if (OrigemCategoria != Domain.OpenFinance.OrigemCategoria.Usuario) VoltarParaAutomatica(categoriaId, origem);
    }

    public void ClassificarPeloUsuario(string categoriaId) => (CategoriaId, OrigemCategoria) = (categoriaId, Domain.OpenFinance.OrigemCategoria.Usuario);

    /// <summary>A categoria que o usuário escolheu deixou de existir: volta para a automática, mesmo a escolhida à mão.</summary>
    public void VoltarParaAutomatica(string? categoriaId, OrigemCategoria? origem) =>
        (CategoriaId, OrigemCategoria) = (categoriaId, categoriaId is null ? null : origem);
}

/// <summary>"Lembrar para as próximas": descrição → categoria, por usuário e sentido.</summary>
public sealed class RegraCategoria : DadoDoUsuario
{
    public string ChaveDescricao { get; private set; } = null!;
    public Direcao Direcao { get; private set; }
    public string CategoriaId { get; private set; } = null!;
    public DateTimeOffset CriadaEm { get; private set; }

    private RegraCategoria() { }

    private RegraCategoria(string usuarioId) : base(usuarioId) { }

    public static RegraCategoria Criar(string usuarioId, string chave, Direcao direcao, string categoriaId, DateTimeOffset agora) =>
        new(usuarioId) { ChaveDescricao = chave, Direcao = direcao, CategoriaId = categoriaId, CriadaEm = agora };

    public void Trocar(string categoriaId) => CategoriaId = categoriaId;
}

/// <summary>Escolha do usuário sobre um grupo de transações (mesma descrição ou mesma pessoa).</summary>
public enum NaturezaDoGrupo
{
    Fixo = 1,
    Variavel = 2,
}

/// <summary>
/// "Isto é fixo" ou "isto é variável", para o grupo da transação (ver <c>AnaliseDePadroes.ChaveDoGrupo</c>).
/// Vence o que o PragFy deduz pelo histórico.
/// </summary>
public sealed class RegraNatureza : DadoDoUsuario
{
    public string ChaveGrupo { get; private set; } = null!;
    public Direcao Direcao { get; private set; }
    public NaturezaDoGrupo Natureza { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }

    private RegraNatureza() { }

    private RegraNatureza(string usuarioId) : base(usuarioId) { }

    public static RegraNatureza Criar(string usuarioId, string chaveGrupo, Direcao direcao, NaturezaDoGrupo natureza, DateTimeOffset agora) =>
        new(usuarioId) { ChaveGrupo = chaveGrupo, Direcao = direcao, Natureza = natureza, CriadaEm = agora };

    public void Trocar(NaturezaDoGrupo natureza) => Natureza = natureza;
}

/// <summary>Caixinha ou aplicação do usuário, como o banco informa. Dinheiro dele, que não é gasto.</summary>
public sealed class Investimento : DadoDaConexao<InvestimentoExterno>
{
    public string Nome { get; private set; } = null!;
    public string Tipo { get; private set; } = null!;
    public string? Subtipo { get; private set; }
    public decimal Saldo { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    private Investimento() { }

    private Investimento(Conexao conexao, InvestimentoExterno e, DateTimeOffset agora) : base(conexao, e.Id) => Atualizar(e, agora);

    public static Investimento Criar(Conexao conexao, InvestimentoExterno e, DateTimeOffset agora) => new(conexao, e, agora);

    public override void Atualizar(InvestimentoExterno e, DateTimeOffset agora)
    {
        Nome = e.Nome.Length > 160 ? e.Nome[..160] : e.Nome;
        Tipo = e.Tipo;
        Subtipo = e.Subtipo;
        Saldo = e.Saldo;
        AtualizadoEm = agora;
    }
}

public enum TipoDivida
{
    CartaoRotativo = 1,
    ChequeEspecial = 2,
    Emprestimo = 3,
    Financiamento = 4,
    Outra = 5,
}

/// <summary>Dívida encontrada pelo Open Finance. O plano de quitação (Marco 4) parte daqui.</summary>
public sealed class Divida : DadoDaConexao<DividaEncontrada>
{
    public TipoDivida Tipo { get; private set; }
    public string Nome { get; private set; } = null!;
    public decimal Saldo { get; private set; }

    /// <summary>Juros ao mês como fração (0,13 = 13% a.m.). Nulo quando o banco não informa.</summary>
    public decimal? TaxaMensal { get; private set; }
    public int? ParcelasRestantes { get; private set; }

    /// <summary>Parcela de empréstimo ou pagamento mínimo do cartão, quando dá para saber.</summary>
    public decimal? ParcelaMensal { get; private set; }

    /// <summary>Quando o empréstimo foi contratado e por quanto, se o banco informa: reconhecem o dinheiro dele entrando na conta.</summary>
    public DateOnly? DataContratacao { get; private set; }
    public decimal? ValorContratado { get; private set; }

    /// <summary>Quantas parcelas o contrato tem e quantas já foram pagas, se o banco informa.</summary>
    public int? ParcelasTotal { get; private set; }
    public int? ParcelasPagas { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }

    private Divida() { }

    private Divida(Conexao conexao, DividaEncontrada d, DateTimeOffset agora) : base(conexao, d.IdExterno) => Atualizar(d, agora);

    public static Divida Criar(Conexao conexao, DividaEncontrada d, DateTimeOffset agora) => new(conexao, d, agora);

    public override void Atualizar(DividaEncontrada d, DateTimeOffset agora)
    {
        Tipo = d.Tipo;
        Nome = d.Nome;
        Saldo = d.Saldo;
        TaxaMensal = d.TaxaMensal;
        ParcelasRestantes = d.ParcelasRestantes;
        ParcelaMensal = d.ParcelaMensal;
        DataContratacao = d.DataContratacao ?? DataContratacao;
        ValorContratado = d.ValorContratado ?? ValorContratado;
        ParcelasTotal = d.ParcelasTotal ?? ParcelasTotal;
        ParcelasPagas = d.ParcelasPagas ?? ParcelasPagas;
        AtualizadaEm = agora;
    }
}

public sealed class Notificacao : DadoDoUsuario
{
    public const string TipoAClassificar = "a-classificar";
    public const string TipoAutorizacaoVencendo = "autorizacao-vencendo";
    public const string TipoErroConexao = "erro-conexao";

    public string Tipo { get; private set; } = null!;
    public string Titulo { get; private set; } = null!;
    public string Texto { get; private set; } = null!;

    /// <summary>Rota do app que a notificação abre (ex.: /classificar).</summary>
    public string? Link { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset? LidaEm { get; private set; }

    /// <summary>Quando o push foi tratado (enviado, ou descartado por já estar lido ou velho). Nulo = ainda não.</summary>
    public DateTimeOffset? PushEnviadoEm { get; private set; }

    /// <summary>Push só vale para avisos recentes: depois disso o aviso fica só dentro do app.</summary>
    public static readonly TimeSpan ValidadeDoPush = TimeSpan.FromHours(24);

    private Notificacao() { }

    private Notificacao(string usuarioId) : base(usuarioId) { }

    /// <summary>O aviso ainda merece ir para o celular?</summary>
    public bool MerecePush(DateTimeOffset agora) => LidaEm is null && agora - CriadaEm <= ValidadeDoPush;

    public void MarcarPushEnviado(DateTimeOffset agora) => PushEnviadoEm ??= agora;

    public static Notificacao Criar(string usuarioId, string tipo, string titulo, string texto, string? link, DateTimeOffset agora) =>
        new(usuarioId) { Tipo = tipo, Titulo = titulo, Texto = texto, Link = link, CriadaEm = agora };

    public void MarcarLida(DateTimeOffset agora) => LidaEm ??= agora;
}
