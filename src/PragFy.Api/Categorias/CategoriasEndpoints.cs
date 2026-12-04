using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Categorias;

/// <param name="Extra">Renda extra (13º, férias, FGTS): conta no mês, mas fica fora do mês típico do plano.</param>
/// <param name="Propria">Criada pelo usuário: dá para editar e apagar.</param>
public sealed record CategoriaResposta(string Id, string Nome, string Cor, string Icone, bool Extra, bool Propria = false);

/// <param name="Destino">Para qual destino do dinheiro (contas da vida, serviços, transações, outros, dívidas) as categorias do grupo vão.</param>
public sealed record GrupoResposta(string Id, string Nome, string Descricao, string Cor, IReadOnlyList<CategoriaResposta> Categorias, Destino Destino);

/// <summary>Receitas; para as despesas, os grupos com as categorias de cada um; e as transferências.</summary>
/// <param name="GruposQueAceitamNova">Os grupos em que o usuário pode criar categoria ("receita" para as receitas).</param>
public sealed record CatalogoResposta(
    IReadOnlyList<CategoriaResposta> Receitas,
    IReadOnlyList<GrupoResposta> Grupos,
    IReadOnlyList<CategoriaResposta> Transferencias,
    IReadOnlyList<string> GruposQueAceitamNova);

/// <param name="GrupoId">Um dos <see cref="CatalogoResposta.GruposQueAceitamNova"/>.</param>
/// <param name="Icone">Ícone do Ionicons com o prefixo "io:" (ex.: "io:barbell-outline").</param>
/// <param name="Cor">Hexadecimal (#rrggbb).</param>
public sealed record NovaCategoriaRequisicao(string Nome, string GrupoId, string Icone, string Cor);

public sealed record EditarCategoriaRequisicao(string Nome, string Icone, string Cor);

/// <param name="Reclassificadas">Quantas transações voltaram para a classificação automática.</param>
public sealed record CategoriaApagadaResposta(int Reclassificadas);

public static class CategoriasEndpoints
{
    public static IEndpointRouteBuilder MapCategorias(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categorias", ListarAsync)
            .WithName("ListarCategorias")
            .WithTags("Categorias")
            .WithSummary("Catálogo de categorias: receitas, os grupos de despesas e as categorias criadas pelo usuário");

        var proprias = app.MapGroup("/api/categorias").WithTags("Categorias").RequireAuthorization();
        proprias.MapPost("/", CriarAsync).WithName("CriarCategoria").WithSummary("Cria uma categoria do usuário, com nome, ícone e cor");
        proprias.MapPut("/{id}", EditarAsync).WithName("EditarCategoria").WithSummary("Muda o nome, o ícone ou a cor de uma categoria do usuário");
        proprias.MapDelete("/{id}", ApagarAsync).WithName("ApagarCategoria")
            .WithSummary("Apaga uma categoria do usuário; as transações dela voltam para a classificação automática");

        return app;
    }

    private static async Task<CatalogoResposta> ListarAsync(PragFyDbContext db, CancellationToken ct)
    {
        var grupos = await db.Grupos.AsNoTracking().OrderBy(g => g.Ordem).ToListAsync(ct);
        var categorias = await db.Categorias.AsNoTracking().OrderBy(c => c.Ordem).ToListAsync(ct);
        // Só as do usuário logado (filtro por usuário); sem login, nenhuma
        var proprias = await db.CategoriasDoUsuario.AsNoTracking().OrderBy(c => c.Ordem).ThenBy(c => c.CriadaEm).ToListAsync(ct);

        static CategoriaResposta Map(Categoria c) => new(c.Id, c.Nome, c.Cor, c.Icone, CatalogoCategorias.Obter(c.Id)?.Extra ?? false);
        static CategoriaResposta MapPropria(CategoriaDoUsuario c) => new(c.Id, c.Nome, c.Cor, c.Icone, false, Propria: true);

        var receitas = categorias.Where(c => c.Tipo == TipoMovimento.Receita).Select(Map)
            .Concat(proprias.Where(c => c.GrupoId == CategoriaDoUsuario.GrupoReceita).Select(MapPropria))
            .ToList();
        var despesasPorGrupo = grupos
            .Select(g => new GrupoResposta(
                g.Id, g.Nome, g.Descricao, g.Cor,
                categorias.Where(c => c.GrupoId == g.Id).Select(Map)
                    .Concat(proprias.Where(c => c.GrupoId == g.Id).Select(MapPropria))
                    .ToList(),
                Destinos.DoGrupo(g.Id) ?? Destino.Outros))
            .ToList();

        var transferencias = categorias.Where(c => c.Tipo == TipoMovimento.Transferencia).Select(Map).ToList();

        return new CatalogoResposta(receitas, despesasPorGrupo, transferencias, [.. CategoriaDoUsuario.GruposPermitidos]);
    }

    private static async Task<Results<Created<CategoriaResposta>, ValidationProblem>> CriarAsync(
        NovaCategoriaRequisicao req, PragFyDbContext db, IUsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var erros = CategoriaDoUsuario.Validar(req.Nome, req.Cor, req.Icone);
        if (!CategoriaDoUsuario.GruposPermitidos.Contains(req.GrupoId ?? ""))
            erros["grupoId"] = ["Essa seção não aceita categoria nova."];
        else if (erros.Count == 0 && await NomeRepetidoAsync(db, req.GrupoId!, req.Nome, null, ct))
            erros["nome"] = ["Já existe uma categoria com esse nome nesta seção."];
        if (erros.Count > 0) return TypedResults.ValidationProblem(erros);

        var ordem = await db.CategoriasDoUsuario.CountAsync(ct);
        var c = CategoriaDoUsuario.Criar(usuario.Id!, req.Nome, req.GrupoId!, req.Cor, req.Icone, ordem, relogio.GetUtcNow());
        db.CategoriasDoUsuario.Add(c);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/categorias/{c.Id}", new CategoriaResposta(c.Id, c.Nome, c.Cor, c.Icone, false, Propria: true));
    }

    private static async Task<Results<Ok<CategoriaResposta>, NotFound, ValidationProblem>> EditarAsync(
        string id, EditarCategoriaRequisicao req, PragFyDbContext db, CancellationToken ct)
    {
        var c = await db.CategoriasDoUsuario.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return TypedResults.NotFound();
        var erros = CategoriaDoUsuario.Validar(req.Nome, req.Cor, req.Icone);
        if (erros.Count == 0 && await NomeRepetidoAsync(db, c.GrupoId, req.Nome, c.Id, ct))
            erros["nome"] = ["Já existe uma categoria com esse nome nesta seção."];
        if (erros.Count > 0) return TypedResults.ValidationProblem(erros);

        c.Editar(req.Nome, req.Cor, req.Icone);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new CategoriaResposta(c.Id, c.Nome, c.Cor, c.Icone, false, Propria: true));
    }

    private static async Task<Results<Ok<CategoriaApagadaResposta>, NotFound>> ApagarAsync(string id, PragFyDbContext db, CancellationToken ct)
    {
        var c = await db.CategoriasDoUsuario.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return TypedResults.NotFound();

        // As regras "lembrar" e as sugestões de economia dela somem; as transações voltam para a classificação automática
        db.RegrasCategoria.RemoveRange(await db.RegrasCategoria.Where(r => r.CategoriaId == id).ToListAsync(ct));
        db.EconomiasSugeridas.RemoveRange(await db.EconomiasSugeridas.Where(e => e.CategoriaId == id).ToListAsync(ct));
        var regras = await db.RegrasCategoria.Where(r => r.CategoriaId != id)
            .ToDictionaryAsync(r => (r.ChaveDescricao, r.Direcao), r => r.CategoriaId, ct);
        var transacoes = await db.Transacoes.Where(t => t.CategoriaId == id).ToListAsync(ct);
        foreach (var t in transacoes)
        {
            var (categoria, origem) = Categorizador.Categorizar(t, regras);
            t.VoltarParaAutomatica(categoria, origem);
        }
        db.CategoriasDoUsuario.Remove(c);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new CategoriaApagadaResposta(transacoes.Count));
    }

    private static async Task<bool> NomeRepetidoAsync(PragFyDbContext db, string grupoId, string nome, string? menos, CancellationToken ct)
    {
        var alvo = nome.Trim().ToLowerInvariant();
        var doGrupo = await db.CategoriasDoUsuario.AsNoTracking().Where(c => c.GrupoId == grupoId && c.Id != menos).Select(c => c.Nome).ToListAsync(ct);
        return doGrupo.Any(n => n.ToLowerInvariant() == alvo)
               || CatalogoCategorias.Categorias.Any(c => (c.GrupoId ?? CategoriaDoUsuario.GrupoReceita) == grupoId && c.Nome.ToLowerInvariant() == alvo);
    }
}
