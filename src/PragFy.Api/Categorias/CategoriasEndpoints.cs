using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Categorias;

/// <param name="Extra">Renda extra (13º, férias, FGTS): conta no mês, mas fica fora do mês típico do plano.</param>
public sealed record CategoriaResposta(string Id, string Nome, string Cor, string Icone, bool Extra);

/// <param name="Destino">Para qual destino do dinheiro (contas da vida, escolhas, dívidas) as categorias do grupo vão.</param>
public sealed record GrupoResposta(string Id, string Nome, string Descricao, string Cor, IReadOnlyList<CategoriaResposta> Categorias, Destino Destino);

/// <summary>Receitas; para as despesas, os grupos com as categorias de cada um; e as transferências.</summary>
public sealed record CatalogoResposta(
    IReadOnlyList<CategoriaResposta> Receitas,
    IReadOnlyList<GrupoResposta> Grupos,
    IReadOnlyList<CategoriaResposta> Transferencias);

public static class CategoriasEndpoints
{
    public static IEndpointRouteBuilder MapCategorias(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/categorias", ListarAsync)
            .WithName("ListarCategorias")
            .WithTags("Categorias")
            .WithSummary("Catálogo de categorias: receitas e os grupos de despesas");

        return app;
    }

    private static async Task<CatalogoResposta> ListarAsync(PragFyDbContext db, CancellationToken ct)
    {
        var grupos = await db.Grupos.AsNoTracking().OrderBy(g => g.Ordem).ToListAsync(ct);
        var categorias = await db.Categorias.AsNoTracking().OrderBy(c => c.Ordem).ToListAsync(ct);

        static CategoriaResposta Map(Categoria c) => new(c.Id, c.Nome, c.Cor, c.Icone, CatalogoCategorias.Obter(c.Id)?.Extra ?? false);

        var receitas = categorias.Where(c => c.Tipo == TipoMovimento.Receita).Select(Map).ToList();
        var despesasPorGrupo = grupos
            .Select(g => new GrupoResposta(
                g.Id, g.Nome, g.Descricao, g.Cor,
                categorias.Where(c => c.GrupoId == g.Id).Select(Map).ToList(),
                Destinos.DoGrupo(g.Id) ?? Destino.Escolhas))
            .ToList();

        var transferencias = categorias.Where(c => c.Tipo == TipoMovimento.Transferencia).Select(Map).ToList();

        return new CatalogoResposta(receitas, despesasPorGrupo, transferencias);
    }
}
