using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Api.Diagnosticos;
using PragFy.Api.Identidade;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

internal static class JsonTeste
{
    public static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}

public class DiagnosticoEndpointsTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private static object Respostas(string texto = "Pago o mínimo do cartão e a dívida não diminui.") => new
    {
        vinculo = "clt", dependentes = "1", gastoGrande = "nao", outraDivida = "carne", investe = "nao",
        objetivos = new[] { "sairdividas", "reserva" }, reacaoQueda = "venderia", experiencia = "nunca",
        rendaMensal = 2350m, custoDeVidaMensal = 2105.50m, reservaAtual = 0m, textoLivre = texto,
    };

    [Fact]
    public async Task Sem_login_os_dados_do_usuario_ficam_fechados()
    {
        var anonimo = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/eu")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/diagnostico")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PutAsJsonAsync("/api/diagnostico", Respostas())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/api/diagnostico/opcoes")).StatusCode);
    }

    [Fact]
    public async Task Salva_le_e_atualiza_o_diagnostico()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "maria@pragfy.test");

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/diagnostico")).StatusCode);

        var salvo = await client.PutAsJsonAsync("/api/diagnostico", Respostas());
        Assert.Equal(HttpStatusCode.OK, salvo.StatusCode);

        var lido = await client.GetFromJsonAsync<DiagnosticoResposta>("/api/diagnostico", JsonTeste.Opcoes);
        Assert.Equal(["sairdividas", "reserva"], lido!.Objetivos);
        Assert.Equal(2105.50m, lido.CustoDeVidaMensal);
        Assert.Equal("Pago o mínimo do cartão e a dívida não diminui.", lido.TextoLivre);

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/diagnostico", Respostas("Agora consegui negociar."))).StatusCode);
        var atualizado = await client.GetFromJsonAsync<DiagnosticoResposta>("/api/diagnostico", JsonTeste.Opcoes);
        Assert.Equal("Agora consegui negociar.", atualizado!.TextoLivre);
    }

    [Fact]
    public async Task Respostas_invalidas_voltam_400_com_o_campo()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "ana@pragfy.test");

        var r = await client.PutAsJsonAsync("/api/diagnostico", new
        {
            vinculo = "xyz", dependentes = "1", gastoGrande = "nao", outraDivida = "nao", investe = "nao",
            objetivos = Array.Empty<string>(), reacaoQueda = "venderia", experiencia = "nunca",
        });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var corpo = await r.Content.ReadAsStringAsync();
        Assert.Contains("vinculo", corpo);
        Assert.Contains("objetivos", corpo);
    }

    [Fact]
    public async Task Um_usuario_nunca_ve_o_diagnostico_de_outro()
    {
        var a = await ApiCliente.CriarUsuarioLogadoAsync(factory, "a@pragfy.test");
        var b = await ApiCliente.CriarUsuarioLogadoAsync(factory, "b@pragfy.test");

        await a.PutAsJsonAsync("/api/diagnostico", Respostas("Segredo do A"));

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/diagnostico")).StatusCode);

        await b.PutAsJsonAsync("/api/diagnostico", Respostas("Segredo do B"));
        var doA = await a.GetFromJsonAsync<DiagnosticoResposta>("/api/diagnostico", JsonTeste.Opcoes);
        var doB = await b.GetFromJsonAsync<DiagnosticoResposta>("/api/diagnostico", JsonTeste.Opcoes);
        Assert.Equal("Segredo do A", doA!.TextoLivre);
        Assert.Equal("Segredo do B", doB!.TextoLivre);
    }

    [Fact]
    public async Task Texto_livre_fica_criptografado_no_banco()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "cripto@pragfy.test");
        const string texto = "Às vezes aposto achando que vou pagar tudo.";
        await client.PutAsJsonAsync("/api/diagnostico", Respostas(texto));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();

        // Sem usuário logado o filtro esconde tudo
        Assert.Empty(await db.Diagnosticos.ToListAsync());

        var colunas = await db.Diagnosticos.IgnoreQueryFilters().Select(d => d.TextoLivreProtegido).ToListAsync();
        Assert.NotEmpty(colunas);
        Assert.DoesNotContain(colunas, c => c != null && c.Contains("aposto"));
    }

    [Fact]
    public async Task Token_de_conta_apagada_ou_com_senha_trocada_deixa_de_valer()
    {
        var apagada = await ApiCliente.CriarUsuarioLogadoAsync(factory, "apagada@pragfy.test");
        var trocou = await ApiCliente.CriarUsuarioLogadoAsync(factory, "trocou@pragfy.test");
        Assert.Equal(HttpStatusCode.NotFound, (await apagada.GetAsync("/api/diagnostico")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Infrastructure.Identidade.Usuario>>();
            await usuarios.DeleteAsync((await usuarios.FindByEmailAsync("apagada@pragfy.test"))!);
            var u = (await usuarios.FindByEmailAsync("trocou@pragfy.test"))!;
            await usuarios.ChangePasswordAsync(u, ApiCliente.Senha, "outra-senha-longa-456");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await apagada.GetAsync("/api/diagnostico")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await trocou.GetAsync("/api/eu")).StatusCode);
    }

    [Fact]
    public async Task Conta_logada_ve_e_muda_o_proprio_nome()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "nome@pragfy.test");

        var r = await client.PutAsJsonAsync("/api/eu", new { nome = "  Diego  " });
        var eu = await r.Content.ReadFromJsonAsync<EuResposta>(JsonTeste.Opcoes);

        Assert.Equal("Diego", eu!.Nome);
        Assert.Equal("nome@pragfy.test", eu.Email);
    }
}
