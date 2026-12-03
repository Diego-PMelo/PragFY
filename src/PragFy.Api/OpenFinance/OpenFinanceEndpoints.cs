using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using PragFy.Api.Edicoes;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Usuarios;
using PragFy.Domain.IA;
using PragFy.Infrastructure.IA;
using PragFy.Infrastructure.OpenFinance;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.OpenFinance;

public sealed record ConexaoResposta(
    Guid Id, string ItemId, string Banco, string? CorBanco, string Status, DateTimeOffset? SincronizadoEm,
    DateTimeOffset? AutorizacaoExpiraEm, bool AutorizacaoVencendo, string? Erro, int Contas);

public sealed record CadastrarConexaoRequisicao(string ItemId);

public sealed record SincronizacaoResposta(ConexaoResposta Conexao, int TransacoesNovas, int Pendentes, int Dividas);

public sealed record InvestimentoResposta(Guid Id, string Banco, string Nome, string Tipo, string? Subtipo, decimal Saldo, DateTimeOffset AtualizadoEm);

public sealed record ContaResposta(Guid Id, Guid ConexaoId, string Banco, TipoConta Tipo, string Nome, string? Numero, decimal Saldo, decimal? LimiteCredito);

public sealed record TransacaoResposta(
    Guid Id, Guid ContaId, string Conta, DateOnly Data, string Descricao, decimal Valor, Direcao Direcao,
    string? CategoriaId, OrigemCategoria? OrigemCategoria, string? CategoriaAgregador, bool Confirmada,
    string? SugestaoCategoriaId, string? SugestaoPorque, string ChaveDescricao, bool Prevista);

public sealed record ExtratoResposta(
    string Mes, decimal Entradas, decimal Saidas, decimal Resultado, int Pendentes,
    IReadOnlyList<TotalPorCategoria> SaidasPorCategoria, IReadOnlyList<TransacaoResposta> Transacoes, decimal SaidasPrevistas,
    decimal Guardado);

/// <summary>Uma transação e quantas outras têm a mesma descrição e o mesmo sentido (o "lembrar" vale para elas).</summary>
public sealed record TransacaoDetalheResposta(TransacaoResposta Transacao, int Iguais);

public sealed record ClassificarRequisicao(string CategoriaId, bool Lembrar);

public sealed record ClassificacaoResposta(TransacaoResposta Transacao, int OutrasClassificadas);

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
        conexoes.MapPost("/{id:guid}/sincronizar", SincronizarAsync).WithName("SincronizarConexao").WithSummary("Sincroniza agora");
        conexoes.MapDelete("/{id:guid}", RemoverConexaoAsync).WithName("RemoverConexao")
            .WithSummary("Remove a conexão e os dados que vieram dela");

        var dados = app.MapGroup("/api").WithTags("Open Finance").RequireAuthorization();
        dados.MapGet("/contas", ListarContasAsync).WithName("ListarContas");
        dados.MapGet("/investimentos", ListarInvestimentosAsync).WithName("ListarInvestimentos")
            .WithSummary("Caixinhas e aplicações, com o saldo informado pelo banco");
        dados.MapGet("/transacoes", ExtratoAsync).WithName("ObterExtrato").WithSummary("Transações e resumo de um mês (?mes=2026-11)");
        dados.MapGet("/transacoes/{id:guid}", ObterTransacaoAsync).WithName("ObterTransacao").WithSummary("Uma transação, para trocar a categoria");
        dados.MapGet("/transacoes/pendentes", PendentesAsync).WithName("ListarPendentes").WithSummary("Transações sem categoria (\"A classificar\")");
        dados.MapPut("/transacoes/{id:guid}/categoria", ClassificarAsync).WithName("ClassificarTransacao")
            .WithSummary("Define a categoria; com \"lembrar\", vale para as próximas com a mesma descrição");
        dados.MapGet("/dividas", ListarDividasAsync).WithName("ListarDividas").WithSummary("Dívidas encontradas pelo Open Finance");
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

        if (!openFinance.Configurado)
            return Indisponivel("Credenciais do Meu Pluggy não configuradas. Defina Pluggy:ClientId e Pluggy:ClientSecret com dotnet user-secrets.");

        if (await db.Conexoes.AnyAsync(c => c.ItemId == itemId, ct))
            return TypedResults.Conflict(new ProblemDetails { Title = "Já conectado", Detail = "Este itemId já está cadastrado." });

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
        await db.SaveChangesAsync(ct);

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
        string? mes, PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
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

        return TypedResults.Ok(new ExtratoResposta(
            inicio.ToString("yyyy-MM", CultureInfo.InvariantCulture), resumo.Entradas, resumo.Saidas, resumo.Resultado,
            resumo.Pendentes, resumo.SaidasPorCategoria, transacoes.Select(t => Mapear(t, nomes, hoje)).ToList(), resumo.SaidasPrevistas, resumo.Guardado));
    }

    private static async Task<Results<Ok<TransacaoDetalheResposta>, NotFound>> ObterTransacaoAsync(
        Guid id, PragFyDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var t = await db.Transacoes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return TypedResults.NotFound();
        var iguais = await db.Transacoes.CountAsync(x => x.Id != id && x.ChaveDescricao == t.ChaveDescricao && x.Direcao == t.Direcao, ct);
        return TypedResults.Ok(new TransacaoDetalheResposta(Mapear(t, await NomesDasContasAsync(db, ct), Hoje(relogio)), iguais));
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

        if (CatalogoCategorias.Obter(req.CategoriaId) is null)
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

    private static async Task<List<InvestimentoResposta>> ListarInvestimentosAsync(PragFyDbContext db, CancellationToken ct) =>
        await (from i in db.Investimentos
               join x in db.Conexoes on i.ConexaoId equals x.Id
               orderby i.Saldo descending
               select new InvestimentoResposta(i.Id, x.Banco, i.Nome, i.Tipo, i.Subtipo, i.Saldo, i.AtualizadoEm))
              .ToListAsync(ct);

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

    private static TransacaoResposta Mapear(Transacao t, IReadOnlyDictionary<Guid, string> contas, DateOnly hoje) => new(
        t.Id, t.ContaId, contas.GetValueOrDefault(t.ContaId, ""), t.Data, t.DescricaoParaExibir, t.Valor, t.Direcao,
        t.CategoriaId, t.OrigemCategoria, t.CategoriaAgregador, t.Confirmada, t.SugestaoCategoriaId, t.SugestaoPorque, t.ChaveDescricao, t.Prevista(hoje));
}
