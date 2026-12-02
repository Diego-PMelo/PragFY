using System.Text.RegularExpressions;
using PragFy.Domain.Categorias;

namespace PragFy.Domain.Tests;

public class CatalogoCategoriasTests
{
    private static readonly IReadOnlyList<Categoria> Categorias = CatalogoCategorias.Categorias;
    private static readonly IReadOnlyList<Grupo> Grupos = CatalogoCategorias.Grupos;

    [Fact]
    public void Ids_das_categorias_sao_unicos()
    {
        Assert.Equal(Categorias.Count, Categorias.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Ids_dos_grupos_sao_unicos()
    {
        Assert.Equal(Grupos.Count, Grupos.Select(g => g.Id).Distinct().Count());
    }

    [Fact]
    public void Toda_despesa_pertence_a_um_grupo_existente()
    {
        var idsDosGrupos = Grupos.Select(g => g.Id).ToHashSet();

        Assert.All(
            Categorias.Where(c => c.Tipo == TipoMovimento.Despesa),
            c => Assert.Contains(c.GrupoId!, idsDosGrupos));
    }

    [Fact]
    public void Receitas_e_transferencias_nao_tem_grupo()
    {
        Assert.All(
            Categorias.Where(c => c.Tipo is TipoMovimento.Receita or TipoMovimento.Transferencia),
            c => Assert.Null(c.GrupoId));
    }

    [Fact]
    public void Pagamento_de_fatura_e_transferencia_entre_contas_nao_sao_gasto()
    {
        Assert.Equal(TipoMovimento.Transferencia, CatalogoCategorias.Obter(CatalogoCategorias.FaturaCartao)!.Tipo);
        Assert.Equal(TipoMovimento.Transferencia, CatalogoCategorias.Obter(CatalogoCategorias.EntreContas)!.Tipo);
        Assert.Equal(TipoMovimento.Transferencia, CatalogoCategorias.Obter(CatalogoCategorias.Investimentos)!.Tipo);
    }

    [Fact]
    public void Todo_grupo_tem_ao_menos_uma_categoria()
    {
        Assert.All(Grupos, g => Assert.Contains(Categorias, c => c.GrupoId == g.Id));
    }

    [Fact]
    public void Cores_estao_em_hexadecimal()
    {
        var hex = new Regex("^#[0-9a-f]{6}$");

        Assert.All(Categorias, c => Assert.Matches(hex, c.Cor));
        Assert.All(Grupos, g => Assert.Matches(hex, g.Cor));
    }

    [Fact]
    public void Apostas_ficam_no_grupo_de_risco()
    {
        var apostas = Assert.Single(Categorias, c => c.Id == "apostas");
        Assert.Equal(CatalogoCategorias.Risco, apostas.GrupoId);
    }
}
