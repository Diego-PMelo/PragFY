using System.Net;
using System.Net.Http.Json;
using PragFy.Api.Edicoes;
using PragFy.Domain.Edicoes;

namespace PragFy.Api.Tests;

/// <summary>
/// Edição Pessoal num banco vazio: a primeira conta (a do dono) pode ser criada; depois o cadastro fecha.
/// Classe própria para ter um banco só dela.
/// </summary>
public class PrimeiroAcessoTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    [Fact]
    public async Task Pessoal_cria_a_conta_do_dono_e_depois_fecha_o_cadastro()
    {
        var client = factory.CreateClient();

        var antes = await client.GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes);
        Assert.Equal(Edicao.Pessoal, antes!.Edicao);
        Assert.True(antes.PrecisaCriarConta);
        Assert.False(antes.PrecisaTokenConfiguracao);   // no desenvolvimento, a conta do dono não pede token
        Assert.False(antes.Funcionalidades.CadastroAberto);
        Assert.False(antes.Funcionalidades.ConexaoPorWidget);

        var dono = await client.PostAsJsonAsync("/api/auth/register", new { email = "dono@pragfy.test", password = ApiCliente.Senha });
        Assert.Equal(HttpStatusCode.OK, dono.StatusCode);

        var depois = await client.GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes);
        Assert.False(depois!.PrecisaCriarConta);

        var intruso = await client.PostAsJsonAsync("/api/auth/register", new { email = "outro@pragfy.test", password = ApiCliente.Senha });
        Assert.Equal(HttpStatusCode.Forbidden, intruso.StatusCode);

        // O dono entra normalmente
        var logado = await ApiCliente.LogarAsync(factory, "dono@pragfy.test");
        Assert.Equal(HttpStatusCode.OK, (await logado.GetAsync("/api/eu")).StatusCode);
    }
}
