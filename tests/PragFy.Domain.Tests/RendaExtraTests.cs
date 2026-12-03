using PragFy.Domain.Categorias;

namespace PragFy.Domain.Tests;

public class RendaExtraTests
{
    [Fact]
    public void Ferias_e_13o_sao_rendas_extras_separadas()
    {
        Assert.True(CatalogoCategorias.Obter(CatalogoCategorias.Ferias)!.Extra);
        Assert.True(CatalogoCategorias.Obter(CatalogoCategorias.DecimoTerceiro)!.Extra);
        Assert.Equal("Saque-aniversário (FGTS)", CatalogoCategorias.Obter(CatalogoCategorias.Fgts)!.Nome);
        Assert.Null(CatalogoCategorias.Obter("ferias-13"));
    }
}
