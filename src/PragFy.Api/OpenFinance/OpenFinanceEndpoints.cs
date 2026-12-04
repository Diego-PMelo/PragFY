using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using PragFy.Api.Edicoes;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Domain.Usuarios;
using PragFy.Domain.IA;
using PragFy.Infrastructure.IA;
using PragFy.Infrastructure.OpenFinance;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Plano;

namespace PragFy.Api.OpenFinance;

public sealed record ConexaoResposta(
    Guid Id, string ItemId, string Banco, string? CorBanco, string Status, DateTimeOffset? SincronizadoEm,
    DateTimeOffset? AutorizacaoExpiraEm, bool AutorizacaoVencendo, string? Erro, int Contas);

public sealed record CadastrarConexaoRequisicao(string ItemId);

public sealed record SincronizacaoResposta(ConexaoResposta Conexao, int TransacoesNovas, int Pendentes, int Dividas);

/// <summary>Resultado de sincronizar todas as conexões ao abrir o app.</summary>
/// <param name="Sincronizadas">Conexões que foram ao banco agora (as sincronizadas há pouco ficam de fora).</param>
/// <param name="TransacoesNovas">Transações novas em todas elas.</param>
public sealed record SincronizacaoGeralResposta(int Sincronizadas, int TransacoesNovas);

public sealed record InvestimentoResposta(Guid Id, string Banco, string Nome, string Tipo, string? Subtipo, decimal Saldo, DateTimeOffset AtualizadoEm);

public sealed record ContaResposta(Guid Id, Guid ConexaoId, string Banco, TipoConta Tipo, string Nome, string? Numero, decimal Saldo, decimal? LimiteCredito);

public sealed record TransacaoResposta(
    Guid Id, Guid ContaId, string Conta, DateOnly Data, string Descricao, decimal Valor, Direcao Direcao,
    string? CategoriaId, OrigemCategoria? OrigemCategoria, string? CategoriaAgregador, bool Confirmada,
    string? SugestaoCategoriaId, string? SugestaoPorque, string ChaveDescricao, bool Prevista, Natureza? Natureza, Destino? Destino,
    string? MeioDePagamento, string? Contraparte, string? ChaveContraparte, string? Servico, bool NoCartao);

public sealed record ExtratoResposta(
    string Mes, decimal Entradas, decimal Saidas, decimal Resultado, int Pendentes,
    IReadOnlyList<TotalPorCategoria> SaidasPorCategoria, IReadOnlyList<TransacaoResposta> Transacoes, decimal SaidasPrevistas,
    decimal Guardado, FixosDoMesResposta? Fixos, IReadOnlyList<TotalPorCategoria> EntradasPorCategoria,
    IReadOnlyList<TotalPorDestino> Destinos, decimal Aplicado, decimal Resgatado);

/// <summary>Uma dívida no patrimônio: quanto falta pagar e, quando o banco informa, as parcelas e os juros.</summary>
public sealed record DividaDoPatrimonio(Guid Id, TipoDivida Tipo, string Nome, decimal Saldo, decimal? ParcelaMensal, int? ParcelasRestantes, decimal? TaxaMensal);

/// <summary>
/// O que o usuário tem e o que deve. No cartão, o limite usado se divide em fatura atual e parcelas futuras;
/// <c>Dividas</c> são os empréstimos e financiamentos, um a um.
/// </summary>
public sealed record PatrimonioResposta(
    decimal NaConta, decimal Guardado, decimal Investido, decimal LimiteUsado, decimal FaturaAtual, decimal ParcelasFuturas,
    IReadOnlyList<DividaDoPatrimonio> Dividas, decimal TotalDasDividas, decimal Deve, bool TemCartao, bool TemInvestimentos);

/// <summary>Um gasto fixo no mês: o que já saiu, ou o valor típico e o dia em que costuma cair.</summary>
public sealed record FixoDoMes(string Nome, string? CategoriaId, decimal Valor, int Dia);

/// <summary>Os gastos fixos do mês atual: quanto se espera, o que já saiu e o que ainda vem.</summary>
public sealed record FixosDoMesResposta(decimal Esperado, decimal JaPago, IReadOnlyList<FixoDoMes> JaPagos, IReadOnlyList<FixoDoMes> AindaVem);

/// <summary>O que o usuário escolheu para a transação: o PragFy decide, fixo ou variável (para o grupo todo) ou só desta vez.</summary>
public enum EscolhaNatureza
{
    Automatico = 0,
    Fixo = 1,
    Variavel = 2,
    SoDestaVez = 3,
}

public sealed record NaturezaRequisicao(EscolhaNatureza Natureza);

/// <summary>Uma transação e quantas outras têm a mesma descrição e o mesmo sentido (o "lembrar" vale para elas).</summary>
/// <param name="Escolha">O que o usuário escolheu sobre fixo/variável; <c>Automatico</c> quando o PragFy decide.</param>
public sealed record TransacaoDetalheResposta(TransacaoResposta Transacao, int Iguais, EscolhaNatureza Escolha);

public sealed record ClassificarRequisicao(string CategoriaId, bool Lembrar);

public sealed record ClassificacaoResposta(TransacaoResposta Transacao, int OutrasClassificadas);

/// <summary>Uma parcela de empréstimo que saiu da conta.</summary>
public sealed record ParcelaPagaResposta(Guid TransacaoId, DateOnly Data, string Descricao, decimal Valor);

/// <summary>O empréstimo em detalhe: o contrato, as parcelas e o que falta pagar.</summary>
/// <param name="ParcelasPagasNoExtrato">Débitos de "Parcelas de dívidas" com o valor da parcela.</param>
/// <param name="PodeMisturar">Outra dívida tem parcela parecida: a lista pode ter parcelas dela.</param>
public sealed record DividaDetalheResposta(
    Guid Id, string Banco, TipoDivida Tipo, string Nome, decimal Saldo, decimal? TaxaMensal, decimal? ParcelaMensal,
    int? ParcelasRestantes, int? ParcelasTotal, int? ParcelasPagas, DateOnly? DataContratacao, decimal? ValorContratado,
    decimal? FaltaPagar, DateOnly? TerminaEm, IReadOnlyList<ParcelaPagaResposta> ParcelasPagasNoExtrato, bool PodeMisturar);

public sealed record DividaResposta(
    Guid Id, string Banco, TipoDivida Tipo, string Nome, decimal Saldo, decimal? TaxaMensal, int? ParcelasRestantes, DateTimeOffset AtualizadaEm);

public static class OpenFinanceEndpoints
{
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static IEndpointRouteBuilder MapOpenFinance(this IEndpointRouteBuilder app)
    {
        var conexoes = app.MapGroup("/api/conexoes").WithTags("Open Finance").RequireAuthorization();
        conexoes.MapGet("/", ListarConexoesAsync).WithName("ListarConexoes").WithSummary("Bancos conectados");
        conexoes.MapPost("/", CadastrarConexaoAsync).WithName("CadastrarConexao")
            .WithSummary("Cadastra um item do Meu Pluggy pelo itemId e já sincroniza (edição Pessoal)");
        conexoes.MapPost("/sincronizar", SincronizarTodasAsync).WithName("SincronizarTodas")
            .WithSummary("Sincroniza todas as conexões (o app chama ao abrir); pula as sincronizadas há menos de 5 minutos");
        conexoes.MapPost("/{id:guid}/sincronizar", SincronizarAsync).WithName("SincronizarConexao").WithSummary("Sincroniza agora");
        conexoes.MapDelete("/{id:guid}", RemoverConexaoAsync).WithName("RemoverConexao")
            .WithSummary("Remove a conexão e os dados que vieram dela");

        var dados = app.MapGroup("/api").WithTags("Open Finance").RequireAuthorization();
        dados.MapGet("/contas", ListarContasAsync).WithName("ListarContas");
        dados.MapGet("/investimentos", ListarInvestimentosAsync).WithName("ListarInvestimentos")
            .WithSummary("Caixinhas e aplicações, com o saldo informado pelo banco");
        dados.MapGet("/transacoes", ExtratoAsync).WithName("ObterExtrato").WithSummary("Transações e resumo de um mês (?mes=2026-11)");
        dados.MapGet("/evolucao", EvolucaoAsync).WithName("ObterEvolucao")
            .WithSummary("Os meses fechados (até o mês passado): receitas, despesas, dívidas e investido, com as categorias (?meses=12)");
        dados.MapGet("/transacoes/{id:guid}", ObterTransacaoAsync).WithName("ObterTransacao").WithSummary("Uma transação, para trocar a categoria");
        dados.MapGet("/transacoes/pendentes", PendentesAsync).WithName("ListarPendentes").WithSummary("Transações sem categoria (\"A classificar\")");
        dados.MapPut("/transacoes/{id:guid}/categoria", ClassificarAsync).WithName("ClassificarTransacao")
            .WithSummary("Define a categoria; com \"lembrar\", vale para as próximas com a mesma descrição");
        dados.MapPut("/transacoes/{id:guid}/natureza", DefinirNaturezaAsync).WithName("DefinirNatureza")
            .WithSummary("Fixo ou variável (vale para o grupo: mesma descrição ou mesma pessoa), só desta vez, ou volta ao automático");
        dados.MapGet("/patrimonio", PatrimonioAsync).WithName("ObterPatrimonio")
            .WithSummary("O que você tem (na conta, guardado, investido) e o que deve (cartão e dívidas, uma a uma)");
        dados.MapGet("/dividas", ListarDividasAsync).WithName("ListarDividas").WithSummary("Dívidas encontradas pelo Open Finance");
        dados.MapGet("/dividas/{id:guid}", ObterDividaAsync).WithName("ObterDivida")
            .WithSummary("Um empréstimo em detalhe: contrato, parcelas, o que falta pagar e as parcelas pagas no extrato");
        dados.MapGet("/cartao/fatura", FaturaAsync).WithName("ObterFatura")
            .WithSummary("A fatura aberta de cada cartão: fixos (assinaturas), compras e as parcelas de cada compra");
        dados.MapGet("/cartao/fatura/paga/{transacaoId:guid}", FaturaPagaAsync).WithName("ObterFaturaPaga")
            .WithSummary("A fatura que um pagamento quitou, com os itens separados e agrupados por categoria");
        return app;
    }

    private static async Task<List<ConexaoResposta>> ListarConexoesAsync(PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var conexoes = await db.Conexoes.AsNoTracking().OrderBy(c => c.CriadoEm).ToListAsync(ct);
        var contas = await db.Contas.GroupBy(c => c.ConexaoId).Select(g => new { g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        return conexoes.Select(c => Mapear(c, contas.GetValueOrDefault(c.Id), agora)).ToList();
    }

    private static async Task<Results<Created<SincronizacaoResposta>, ValidationProblem, ProblemHttpResult, Conflict<ProblemDetails>>> CadastrarConexaoAsync(
        CadastrarConexaoRequisicao req, PragFyDbContext db, IOpenFinanceProvider openFinance, SincronizadorOpenFinance sincronizador,
        IUsuarioAtual usuario, IFeatureManager features, ServicoIA ia, TimeProvider relogio, CancellationToken ct)
    {
        if (await features.IsEnabledAsync(Funcionalidades.ConexaoPorWidget))
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Conexão pelo widget",
                Detail = "Nesta edição os bancos são conectados pelo widget dentro do app.",
            });

        var itemId = req.ItemId?.Trim() ?? "";
        if (!Guid.TryParse(itemId, out _))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["itemId"] = ["Cole o itemId do Dashboard da Pluggy (formato 1a2b3c4d-...)."],
            });

        if (!await openFinance.ConfiguradoAsync(ct))
            return Indisponivel("Esta conta ainda não tem as credenciais do Meu Pluggy. Cadastre o Client ID e o Client Secret antes de conectar um banco.");

        // O itemId é único no sistema inteiro, não só por usuário: quem cola o itemId de outra pessoa não lê o banco dela
        var dono = await db.Conexoes.IgnoreQueryFilters().Where(c => c.ItemId == itemId).Select(c => c.UsuarioId).FirstOrDefaultAsync(ct);
        if (dono is not null)
            return JaConectado(dono == usuario.Id);

        ItemExterno? item;
        try
        {
            item = await openFinance.ObterItemAsync(itemId, ct);
        }
        catch (OpenFinanceIndisponivelException e)
        {
            return Indisponivel(e.Message);
        }

        if (item is null)
            return TypedResults.Problem(
                "A Pluggy não encontrou este itemId com as suas credenciais. Confira se ele aparece em Connected Items, na página Demo do Dashboard.",
                statusCode: StatusCodes.Status404NotFound, title: "Item não encontrado");

        var agora = relogio.GetUtcNow();
        var conexao = Conexao.Criar(usuario.Id!, item, Conexao.OrigemMeuPluggy, agora);
        db.Conexoes.Add(conexao);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            // Dois cadastros do mesmo itemId ao mesmo tempo: o índice único segura o segundo
            return JaConectado(false);
        }

        try
        {
            var r = await sincronizador.SincronizarAsync(conexao.Id, ct);
            await SugerirCategoriasSePossivelAsync(ia, r, ct);
            return TypedResults.Created($"/api/conexoes/{conexao.Id}", await RespostaSincronizacaoAsync(db, conexao.Id, r, agora, ct));
        }
        catch (OpenFinanceIndisponivelException e)
        {
            return Indisponivel(e.Message);
        }
    }

    private static async Task<Results<Ok<SincronizacaoResposta>, NotFound, ProblemHttpResult>> SincronizarAsync(
        Guid id, PragFyDbContext db, SincronizadorOpenFinance sincronizador, ServicoIA ia, TimeProvider relogio, CancellationToken ct)
    {
        if (!await db.Conexoes.AnyAsync(c => c.Id == id, ct))
            return TypedResults.NotFound();
        try
        {
            var r = await sincronizador.SincronizarAsync(id, ct);
            await SugerirCategoriasSePossivelAsync(ia, r, ct);
            return TypedResults.Ok(await RespostaSincronizacaoAsync(db, id, r, relogio.GetUtcNow(), ct));
        }
        catch (OpenFinanceIndisponivelException e)
        {
            return Indisponivel(e.Message);
        }
    }

    /// <summary>Intervalo mínimo entre duas sincronizações da mesma conexão quando o app abre.</summary>
    public static readonly TimeSpan IntervaloAoAbrir = TimeSpan.FromMinutes(5);

    private static async Task<SincronizacaoGeralResposta> SincronizarTodasAsync(
        PragFyDbContext db, SincronizadorOpenFinance sincronizador, ServicoIA ia, TimeProvider relogio, CancellationToken ct)
    {
        var limite = relogio.GetUtcNow() - IntervaloAoAbrir;
        var ids = await db.Conexoes.Where(c => c.SincronizadoEm == null || c.SincronizadoEm < limite).Select(c => c.Id).ToListAsync(ct);
        int sincronizadas = 0, novas = 0;
        foreach (var id in ids)
        {
            // Um banco fora do ar não impede os outros; o erro fica na conexão e vira aviso
            try
            {
                var r = await sincronizador.SincronizarAsync(id, ct);
                await SugerirCategoriasSePossivelAsync(ia, r, ct);
                sincronizadas++;
                novas += r.TransacoesNovas;
            }
            catch (Exception e) when (e is not OperationCanceledException) { }
        }
        return new SincronizacaoGeralResposta(sincronizadas, novas);
    }

    private static async Task<Results<NoContent, NotFound>> RemoverConexaoAsync(Guid id, PragFyDbContext db, CancellationToken ct)
    {
        var conexao = await db.Conexoes.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (conexao is null)
            return TypedResults.NotFound();
        db.Conexoes.Remove(conexao);   // contas, transações e dívidas saem em cascata
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<List<ContaResposta>> ListarContasAsync(PragFyDbContext db, CancellationToken ct) =>
        await (from c in db.Contas
               join x in db.Conexoes on c.ConexaoId equals x.Id
               orderby x.Banco, c.Nome
               select new ContaResposta(c.Id, c.ConexaoId, x.Banco, c.Tipo, c.Nome, c.Numero, c.Saldo, c.LimiteCredito))
              .ToListAsync(ct);

    private static async Task<Results<Ok<ExtratoResposta>, ValidationProblem>> ExtratoAsync(
        string? mes, PragFyDbContext db, ServicoPlano plano, TimeProvider relogio, CancellationToken ct)
    {
        DateOnly inicio;
        var hoje = Hoje(relogio);
        if (string.IsNullOrEmpty(mes))
        {
            inicio = new DateOnly(hoje.Year, hoje.Month, 1);
        }
        else if (!DateOnly.TryParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out inicio))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["mes"] = ["Use o formato AAAA-MM, como 2026-11."] });
        }

        var fim = inicio.AddMonths(1);
        var transacoes = await db.Transacoes.AsNoTracking()
            .Where(t => t.Data >= inicio && t.Data < fim)
            .OrderByDescending(t => t.Data).ThenBy(t => t.Descricao)
            .ToListAsync(ct);
        var nomes = await NomesDasContasAsync(db, ct);
        var resumo = CalculoResumoMensal.Calcular(transacoes, hoje);
        var perfil = await plano.PerfilDoMesAsync(ct);
        var fixos = perfil is { PorPadroes: true } && inicio == AnaliseDePadroes.InicioDoMes(hoje) ? FixosDoMes(perfil, transacoes, hoje) : null;

        return TypedResults.Ok(new ExtratoResposta(
            inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture), resumo.Entradas, resumo.Saidas, resumo.Resultado,
            resumo.Pendentes, resumo.SaidasPorCategoria, transacoes.Select(t => Mapear(t, nomes, hoje, perfil)).ToList(), resumo.SaidasPrevistas,
            resumo.Guardado, fixos, resumo.EntradasPorCategoria, resumo.Destinos, resumo.Aplicado, resumo.Resgatado));
    }

    /// <summary>
    /// A evolução da conta mês a mês: os últimos <paramref name="meses"/> meses fechados (o mês atual ainda não fechou),
    /// a partir do primeiro com transações.
    /// </summary>
    private static async Task<Results<Ok<List<MesDaEvolucao>>, ValidationProblem>> EvolucaoAsync(
        int? meses, PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var quantos = meses ?? 12;
        if (quantos is < 1 or > 24)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["meses"] = ["Use de 1 a 24 meses."] });

        var hoje = Hoje(relogio);
        var fim = new DateOnly(hoje.Year, hoje.Month, 1);
        var inicio = fim.AddMonths(-quantos);
        var transacoes = await db.Transacoes.AsNoTracking().Where(t => t.Data >= inicio && t.Data < fim).ToListAsync(ct);
        return TypedResults.Ok(CalculoEvolucao.Calcular(transacoes, inicio, fim, hoje).ToList());
    }

    /// <summary>Os gastos fixos comparados com o mês: os que já saíram e os que ainda vêm, com o dia típico.</summary>
    private static FixosDoMesResposta FixosDoMes(PerfilDoMes perfil, IReadOnlyList<Transacao> doMes, DateOnly hoje)
    {
        var saidas = perfil.Fixos.Where(f => f.Direcao == Direcao.Saida && f.ValorTipico > 0).ToList();
        var jaPagos = new List<FixoDoMes>();
        var aindaVem = new List<FixoDoMes>();
        foreach (var f in saidas)
        {
            var pagas = doMes.Where(t => t.Direcao == Direcao.Saida && !t.Prevista(hoje) && perfil.FixoDe(t)?.Chave == f.Chave).ToList();
            if (pagas.Count > 0) jaPagos.Add(new(f.Nome, f.CategoriaId, pagas.Sum(t => t.Valor), pagas.Min(t => t.Data).Day));
            else aindaVem.Add(new(f.Nome, f.CategoriaId, f.ValorTipico, f.DiaTipico));
        }
        return new FixosDoMesResposta(saidas.Sum(f => f.ValorTipico), jaPagos.Sum(f => f.Valor),
            jaPagos.OrderBy(f => f.Dia).ToList(), aindaVem.OrderBy(f => f.Dia).ToList());
    }

    private static async Task<Results<Ok<TransacaoDetalheResposta>, NotFound>> ObterTransacaoAsync(
        Guid id, PragFyDbContext db, ServicoPlano plano, TimeProvider relogio, CancellationToken ct)
    {
        var t = await db.Transacoes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return TypedResults.NotFound();
        var iguais = await db.Transacoes.CountAsync(x => x.Id != id && x.ChaveDescricao == t.ChaveDescricao && x.Direcao == t.Direcao, ct);
        var chave = AnaliseDePadroes.ChaveDoGrupo(t);
        var regra = await db.RegrasNatureza.AsNoTracking().SingleOrDefaultAsync(r => r.ChaveGrupo == chave && r.Direcao == t.Direcao, ct);
        var escolha = t.SoDestaVez ? EscolhaNatureza.SoDestaVez
            : regra?.Natureza switch { NaturezaDoGrupo.Fixo => EscolhaNatureza.Fixo, NaturezaDoGrupo.Variavel => EscolhaNatureza.Variavel, _ => EscolhaNatureza.Automatico };
        var perfil = await plano.PerfilDoMesAsync(ct);
        return TypedResults.Ok(new TransacaoDetalheResposta(Mapear(t, await NomesDasContasAsync(db, ct), Hoje(relogio), perfil), iguais, escolha));
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> DefinirNaturezaAsync(
        Guid id, NaturezaRequisicao req, PragFyDbContext db, IUsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        if (!Enum.IsDefined(req.Natureza))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["natureza"] = ["Escolha Automatico, Fixo, Variavel ou SoDestaVez."] });
        var t = await db.Transacoes.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return TypedResults.NotFound();

        // Fixo e variável valem para o grupo (a mesma descrição, ou a mesma pessoa nos Pix); "só desta vez", para esta transação
        var chave = AnaliseDePadroes.ChaveDoGrupo(t);
        var regra = await db.RegrasNatureza.SingleOrDefaultAsync(r => r.ChaveGrupo == chave && r.Direcao == t.Direcao, ct);
        t.MarcarSoDestaVez(req.Natureza == EscolhaNatureza.SoDestaVez);
        if (req.Natureza is EscolhaNatureza.Fixo or EscolhaNatureza.Variavel)
        {
            var natureza = req.Natureza == EscolhaNatureza.Fixo ? NaturezaDoGrupo.Fixo : NaturezaDoGrupo.Variavel;
            if (regra is null) db.RegrasNatureza.Add(RegraNatureza.Criar(usuario.Id!, chave, t.Direcao, natureza, relogio.GetUtcNow()));
            else regra.Trocar(natureza);
        }
        else if (req.Natureza == EscolhaNatureza.Automatico && regra is not null)
        {
            db.RegrasNatureza.Remove(regra);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<List<TransacaoResposta>> PendentesAsync(PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var pendentes = await db.Transacoes.AsNoTracking().Where(t => t.CategoriaId == null)
            .OrderByDescending(t => t.Data).ToListAsync(ct);
        var nomes = await NomesDasContasAsync(db, ct);
        return pendentes.Select(t => Mapear(t, nomes, Hoje(relogio))).ToList();
    }

    /// <summary>Hoje no fuso de Brasília.</summary>
    private static DateOnly Hoje(TimeProvider relogio) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Brasilia).DateTime);

    private static async Task<Results<Ok<ClassificacaoResposta>, NotFound, ValidationProblem>> ClassificarAsync(
        Guid id, ClassificarRequisicao req, PragFyDbContext db, IUsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var transacao = await db.Transacoes.SingleOrDefaultAsync(t => t.Id == id, ct);
        if (transacao is null)
            return TypedResults.NotFound();

        if (CatalogoCategorias.Obter(req.CategoriaId) is null
            || (CategoriaDoUsuario.EhDoUsuario(req.CategoriaId) && !await db.CategoriasDoUsuario.AnyAsync(c => c.Id == req.CategoriaId, ct)))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["categoriaId"] = ["Categoria inexistente."] });
        if (!Categorizador.CategoriaCombina(req.CategoriaId, transacao.Direcao))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["categoriaId"] = [transacao.Direcao == Direcao.Entrada
                    ? "Uma entrada só pode ser receita ou transferência."
                    : "Uma saída só pode ser despesa ou transferência."],
            });

        transacao.ClassificarPeloUsuario(req.CategoriaId);

        var outras = 0;
        if (req.Lembrar)
        {
            var regra = await db.RegrasCategoria.SingleOrDefaultAsync(
                r => r.ChaveDescricao == transacao.ChaveDescricao && r.Direcao == transacao.Direcao, ct);
            if (regra is null)
                db.RegrasCategoria.Add(RegraCategoria.Criar(usuario.Id!, transacao.ChaveDescricao, transacao.Direcao, req.CategoriaId, relogio.GetUtcNow()));
            else
                regra.Trocar(req.CategoriaId);

            // Vale também para as que já chegaram com a mesma descrição (menos as que o usuário já escolheu)
            var mesmas = await db.Transacoes
                .Where(t => t.Id != transacao.Id && t.ChaveDescricao == transacao.ChaveDescricao && t.Direcao == transacao.Direcao
                            && (t.OrigemCategoria == null || t.OrigemCategoria != OrigemCategoria.Usuario))
                .ToListAsync(ct);
            foreach (var t in mesmas)
                t.AplicarCategoriaAutomatica(req.CategoriaId, OrigemCategoria.Regra);
            outras = mesmas.Count;
        }

        await db.SaveChangesAsync(ct);

        // Nada mais pendente: o aviso "A classificar" já foi atendido
        if (!await db.Transacoes.AnyAsync(t => t.CategoriaId == null, ct))
        {
            var avisos = await db.Notificacoes.Where(n => n.Tipo == Notificacao.TipoAClassificar && n.LidaEm == null).ToListAsync(ct);
            avisos.ForEach(n => n.MarcarLida(relogio.GetUtcNow()));
            await db.SaveChangesAsync(ct);
        }

        var nomes = await NomesDasContasAsync(db, ct);
        return TypedResults.Ok(new ClassificacaoResposta(Mapear(transacao, nomes, Hoje(relogio)), outras));
    }

    private static async Task<PatrimonioResposta> PatrimonioAsync(PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var hoje = Hoje(relogio);
        var contas = await db.Contas.AsNoTracking().ToListAsync(ct);
        var investimentos = await db.Investimentos.AsNoTracking().ToListAsync(ct);
        var cartoes = contas.Where(c => c.Tipo == TipoConta.Cartao).Select(c => c.Id).ToList();
        var futurasNoCartao = await db.Transacoes.AsNoTracking().Where(t => cartoes.Contains(t.ContaId) && t.Data > hoje).ToListAsync(ct);
        var p = CalculoPatrimonio.Calcular(contas, investimentos, await db.Dividas.AsNoTracking().ToListAsync(ct), futurasNoCartao, hoje);
        return new PatrimonioResposta(p.NaConta, p.Guardado, p.Investido, p.LimiteUsado, p.FaturaAtual, p.ParcelasFuturas,
            p.Dividas.Select(d => new DividaDoPatrimonio(d.Id, d.Tipo, d.Nome, d.Saldo, d.ParcelaMensal, d.ParcelasRestantes, d.TaxaMensal)).ToList(),
            p.TotalDasDividas, p.Deve, cartoes.Count > 0, investimentos.Count > 0);
    }

    private static async Task<List<InvestimentoResposta>> ListarInvestimentosAsync(PragFyDbContext db, CancellationToken ct) =>
        await (from i in db.Investimentos
               join x in db.Conexoes on i.ConexaoId equals x.Id
               orderby i.Saldo descending
               select new InvestimentoResposta(i.Id, x.Banco, i.Nome, i.Tipo, i.Subtipo, i.Saldo, i.AtualizadoEm))
              .ToListAsync(ct);

    private static async Task<Results<Ok<DividaDetalheResposta>, NotFound>> ObterDividaAsync(
        Guid id, PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var dividas = await db.Dividas.AsNoTracking().ToListAsync(ct);
        if (dividas.FirstOrDefault(d => d.Id == id) is not { } divida)
            return TypedResults.NotFound();
        var banco = await db.Conexoes.Where(c => c.Id == divida.ConexaoId).Select(c => c.Banco).FirstAsync(ct);
        var parcelas = await db.Transacoes.AsNoTracking().Where(t => t.CategoriaId == "parcelas" && t.Direcao == Direcao.Saida).ToListAsync(ct);
        var d = CalculoEmprestimo.Detalhar(divida, dividas, parcelas, Hoje(relogio));
        return TypedResults.Ok(new DividaDetalheResposta(
            divida.Id, banco, divida.Tipo, divida.Nome, divida.Saldo, divida.TaxaMensal, divida.ParcelaMensal,
            divida.ParcelasRestantes, divida.ParcelasTotal, divida.ParcelasPagas, divida.DataContratacao, divida.ValorContratado,
            d.FaltaPagar, d.TerminaEm, d.ParcelasPagasNoExtrato.Select(t => new ParcelaPagaResposta(t.Id, t.Data, t.DescricaoParaExibir, t.Valor)).ToList(),
            d.PodeMisturar));
    }

    private static async Task<List<FaturaDetalhada>> FaturaAsync(PragFyDbContext db, ServicoPlano plano, TimeProvider relogio, CancellationToken ct)
    {
        var hoje = Hoje(relogio);
        var cartoes = await db.Contas.AsNoTracking().Where(c => c.Tipo == TipoConta.Cartao).OrderBy(c => c.Nome).ToListAsync(ct);
        var ids = cartoes.Select(c => c.Id).ToList();
        var lancamentos = await db.Transacoes.AsNoTracking().Where(t => ids.Contains(t.ContaId)).ToListAsync(ct);
        var perfil = await plano.PerfilDoMesAsync(ct);
        return cartoes.Select(c => CalculoFatura.Montar(
                c, lancamentos.Where(t => t.ContaId == c.Id).ToList(),
                t => perfil is { PorPadroes: true } ? perfil.Natureza(t) : null, hoje))
            .ToList();
    }

    private static async Task<Results<Ok<FaturaDetalhada>, NotFound>> FaturaPagaAsync(
        Guid transacaoId, PragFyDbContext db, ServicoPlano plano, CancellationToken ct)
    {
        var pagamento = await db.Transacoes.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == transacaoId && !t.NoCartao && t.Direcao == Direcao.Saida && t.CategoriaId == CatalogoCategorias.FaturaCartao, ct);
        if (pagamento is null) return TypedResults.NotFound();
        var cartoes = await db.Contas.AsNoTracking().Where(c => c.Tipo == TipoConta.Cartao).ToListAsync(ct);
        if (cartoes.Count == 0) return TypedResults.NotFound();

        // Pouco mais de um ano antes do pagamento: o ciclo e as parcelas anteriores de cada compra (para a situação de cada uma)
        var ids = cartoes.Select(c => c.Id).ToList();
        var desde = pagamento.Data.AddMonths(-14);
        var lancamentos = await db.Transacoes.AsNoTracking().Where(t => ids.Contains(t.ContaId) && t.Data >= desde).ToListAsync(ct);
        var perfil = await plano.PerfilDoMesAsync(ct);
        // Com mais de um cartão, o pagamento é do que tem a fatura mais perto do valor pago
        var fatura = cartoes
            .Select(c => CalculoFatura.MontarPaga(c, lancamentos.Where(t => t.ContaId == c.Id).ToList(), pagamento,
                t => perfil is { PorPadroes: true } ? perfil.Natureza(t) : null))
            .MinBy(f => Math.Abs(f.Outros));
        return TypedResults.Ok(fatura!);
    }

    private static async Task<List<DividaResposta>> ListarDividasAsync(PragFyDbContext db, CancellationToken ct) =>
        await (from d in db.Dividas
               join x in db.Conexoes on d.ConexaoId equals x.Id
               orderby d.TaxaMensal descending, d.Saldo descending
               select new DividaResposta(d.Id, x.Banco, d.Tipo, d.Nome, d.Saldo, d.TaxaMensal, d.ParcelasRestantes, d.AtualizadaEm))
              .ToListAsync(ct);

    /// <summary>Com a IA ligada (chave no servidor e preferência do usuário), as pendentes novas já ganham uma sugestão. Se a IA falhar, a sincronização vale mesmo assim.</summary>
    private static async Task SugerirCategoriasSePossivelAsync(ServicoIA ia, ResultadoSincronizacao r, CancellationToken ct)
    {
        if (r.Pendentes == 0 || !await ia.LigadaAsync(ct)) return;
        try { await ia.SugerirCategoriasAsync(ct); }
        catch (Exception e) when (e is IaIndisponivelException or IaRecusouException or HttpRequestException) { }
    }

    private static Conflict<ProblemDetails> JaConectado(bool doProprioUsuario) =>
        TypedResults.Conflict(new ProblemDetails
        {
            Title = "Já conectado",
            Detail = doProprioUsuario
                ? "Este itemId já está cadastrado."
                : "Este itemId já está ligado a outra conta do PragFy. Cada banco conectado pertence a uma conta só.",
        });

    private static ProblemHttpResult Indisponivel(string detalhe) =>
        TypedResults.Problem(detalhe, statusCode: StatusCodes.Status503ServiceUnavailable, title: "Open Finance indisponível");

    private static async Task<SincronizacaoResposta> RespostaSincronizacaoAsync(
        PragFyDbContext db, Guid conexaoId, ResultadoSincronizacao r, DateTimeOffset agora, CancellationToken ct)
    {
        var conexao = await db.Conexoes.AsNoTracking().SingleAsync(c => c.Id == conexaoId, ct);
        return new SincronizacaoResposta(Mapear(conexao, r.Contas, agora), r.TransacoesNovas, r.Pendentes, r.Dividas);
    }

    private static Task<Dictionary<Guid, string>> NomesDasContasAsync(PragFyDbContext db, CancellationToken ct) =>
        (from c in db.Contas join x in db.Conexoes on c.ConexaoId equals x.Id select new { c.Id, Nome = x.Banco + " · " + c.Nome })
            .ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

    private static ConexaoResposta Mapear(Conexao c, int contas, DateTimeOffset agora) => new(
        c.Id, c.ItemId, c.Banco, c.CorBanco, c.Status, c.SincronizadoEm, c.AutorizacaoExpiraEm,
        c.AutorizacaoVencendo(agora), c.ErroSincronizacao, contas);

    private static TransacaoResposta Mapear(Transacao t, IReadOnlyDictionary<Guid, string> contas, DateOnly hoje, PerfilDoMes? perfil = null) => new(
        t.Id, t.ContaId, contas.GetValueOrDefault(t.ContaId, ""), t.Data, t.DescricaoParaExibir, t.Valor, t.Direcao,
        t.CategoriaId, t.OrigemCategoria, t.CategoriaAgregador, t.Confirmada, t.SugestaoCategoriaId, t.SugestaoPorque, t.ChaveDescricao, t.Prevista(hoje),
        perfil is { PorPadroes: true } ? perfil.Natureza(t) : null,
        Destinos.DaTransacao(t),
        t.Meio, t.ContraparteParaExibir, t.ChaveContraparte, t.Servico, t.NoCartao);
}
