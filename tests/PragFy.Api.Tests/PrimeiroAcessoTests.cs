using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using PragFy.Api.Edicoes;
using PragFy.Domain.Edicoes;

namespace PragFy.Api.Tests;

/// <summary>
/// Edição Pessoal num banco vazio. O cadastro fica aberto: cada conta usa o próprio Meu Pluggy (docs/decisoes.md #4).
/// Com o CadastroAberto desligado, só a conta do dono pode ser criada. Classe própria para ter um banco só dela.
/// </summary>
public class PrimeiroAcessoTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    [Fact]
    public async Task Pessoal_cria_a_conta_do_dono_e_as_de_outras_pessoas()
    {
        var client = factory.CreateClient();

        var antes = await client.GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes);
        Assert.Equal(Edicao.Pessoal, antes!.Edicao);
        Assert.False(antes.PrecisaTokenConfiguracao);
        Assert.True(antes.Funcionalidades.CadastroAberto);
        Assert.False(antes.Funcionalidades.ConexaoPorWidget);

        // A conta do dono pode já existir (o outro teste desta classe); se não existe, é criada agora
        if (antes.PrecisaCriarConta)
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsJsonAsync("/api/auth/register", new { email = "dono@pragfy.test", password = ApiCliente.Senha })).StatusCode);
        Assert.False((await client.GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes))!.PrecisaCriarConta);

        // Outra pessoa (com o próprio Meu Pluggy) também cria a conta dela
        var outra = await client.PostAsJsonAsync("/api/auth/register", new { email = "familia@pragfy.test", password = ApiCliente.Senha });
        Assert.Equal(HttpStatusCode.OK, outra.StatusCode);

        var logado = await ApiCliente.LogarAsync(factory, "familia@pragfy.test");
        Assert.Equal(HttpStatusCode.OK, (await logado.GetAsync("/api/eu")).StatusCode);
    }

    [Fact]
    public async Task Com_o_cadastro_fechado_so_a_conta_do_dono_e_criada()
    {
        await using var fechado = factory.WithWebHostBuilder(b => b.UseSetting("FeatureManagement:CadastroAberto", "false"));
        var client = fechado.CreateClient();

        var config = await client.GetFromJsonAsync<ConfigResposta>("/api/config", JsonTeste.Opcoes);
        Assert.False(config!.Funcionalidades.CadastroAberto);

        // A conta do dono pode já existir (o outro teste desta classe); se não existe, é criada agora
        if (config.PrecisaCriarConta)
            Assert.Equal(HttpStatusCode.OK,
                (await client.PostAsJsonAsync("/api/auth/register", new { email = "dono@pragfy.test", password = ApiCliente.Senha })).StatusCode);

        var intruso = await client.PostAsJsonAsync("/api/auth/register", new { email = "outro@pragfy.test", password = ApiCliente.Senha });
        Assert.Equal(HttpStatusCode.Forbidden, intruso.StatusCode);
    }
}
