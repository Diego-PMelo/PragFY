using System.Net;
using System.Net.Http.Json;
using PragFy.Api.Categorias;

namespace PragFy.Api.Tests;

public class CategoriasEndpointsTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_responde_200_com_o_banco_no_ar()
    {
        var resposta = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Categorias_vem_do_banco_com_receitas_e_grupos()
    {
        var catalogo = await _client.GetFromJsonAsync<CatalogoResposta>("/api/categorias", JsonTeste.Opcoes);

        Assert.NotNull(catalogo);
        Assert.Equal(12, catalogo.Receitas.Count);
        Assert.Equal(
            ["essencial", "ajustavel", "custo-dinheiro", "risco", "divida", "transacoes", "servicos"],
            catalogo.Grupos.Select(g => g.Id));
        Assert.Equal(22, catalogo.Grupos.Sum(g => g.Categorias.Count));
        Assert.Equal(["pix-saida", "ted-saida"], catalogo.Grupos.Single(g => g.Id == "transacoes").Categorias.Select(c => c.Id));
        Assert.Contains(catalogo.Grupos.Single(g => g.Id == "risco").Categorias, c => c.Id == "apostas");
        Assert.Equal(["entre-contas", "fatura-cartao", "investimentos"], catalogo.Transferencias.Select(c => c.Id));
    }
}
