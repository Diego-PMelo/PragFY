using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Api.Identidade;
using PragFy.Api.Notificacoes;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

public class PushEContaTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private static string NovoToken() => $"ExponentPushToken[{Guid.NewGuid():N}]";

    private async Task<(HttpClient Client, string UsuarioId)> UsuarioComCelularAsync(string email, string token)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        var r = await client.PutAsJsonAsync("/api/dispositivos", new { token, plataforma = "android" });
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var eu = await client.GetFromJsonAsync<EuResposta>("/api/eu", JsonTeste.Opcoes);
        return (client, eu!.Id);
    }

    private async Task AvisarAsync(string usuarioId, string titulo, TimeSpan idade = default, bool lida = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
        var n = Notificacao.Criar(usuarioId, Notificacao.TipoAClassificar, titulo, "Toque para ver.", "/classificar", DateTimeOffset.UtcNow - idade);
        if (lida) n.MarcarLida(DateTimeOffset.UtcNow);
        db.Notificacoes.Add(n);
        await db.SaveChangesAsync();
    }

    private Task RodarJobAsync() => factory.Services.GetRequiredService<EnvioDePushJob>().EnviarPendentesAsync(CancellationToken.None);

    private async Task<int> DispositivosComAsync(string token)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PragFyDbContext>().Dispositivos.IgnoreQueryFilters().CountAsync(d => d.Token == token);
    }

    [Fact]
    public async Task Registro_do_celular_valida_o_token_e_nao_duplica()
    {
        var token = NovoToken();
        var (client, _) = await UsuarioComCelularAsync("celular@pragfy.test", token);

        var invalido = await client.PutAsJsonAsync("/api/dispositivos", new { token = "qualquer-coisa", plataforma = "android" });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        var plataforma = await client.PutAsJsonAsync("/api/dispositivos", new { token, plataforma = "windows" });
        Assert.Equal(HttpStatusCode.BadRequest, plataforma.StatusCode);

        // Abrir o app de novo só confirma o mesmo celular
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/dispositivos", new { token, plataforma = "android" })).StatusCode);
        Assert.Equal(1, await DispositivosComAsync(token));

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/dispositivos/remover", new { token })).StatusCode);
        Assert.Equal(0, await DispositivosComAsync(token));
    }

    [Fact]
    public async Task Celular_que_troca_de_conta_passa_para_a_nova_conta()
    {
        var token = NovoToken();
        var (_, primeiro) = await UsuarioComCelularAsync("troca-1@pragfy.test", token);
        var (_, segundo) = await UsuarioComCelularAsync("troca-2@pragfy.test", token);

        await AvisarAsync(primeiro, "Aviso da conta antiga");
        await AvisarAsync(segundo, "Aviso da conta nova");
        await RodarJobAsync();

        Assert.Equal(["Aviso da conta nova"], factory.Push.Para(token).Select(m => m.Titulo));
    }

    [Fact]
    public async Task Aviso_novo_vira_push_uma_vez_so_e_aviso_lido_ou_velho_nao()
    {
        var token = NovoToken();
        var (_, usuarioId) = await UsuarioComCelularAsync("push@pragfy.test", token);
        await AvisarAsync(usuarioId, "3 transações para classificar");
        await AvisarAsync(usuarioId, "Aviso de anteontem", idade: TimeSpan.FromDays(2));
        await AvisarAsync(usuarioId, "Aviso já lido", lida: true);

        await RodarJobAsync();
        await RodarJobAsync();

        var enviada = Assert.Single(factory.Push.Para(token));
        Assert.Equal("3 transações para classificar", enviada.Titulo);
        Assert.Equal("/classificar", enviada.Link);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
        Assert.False(await db.Notificacoes.IgnoreQueryFilters().AnyAsync(n => n.UsuarioId == usuarioId && n.PushEnviadoEm == null));
    }

    [Fact]
    public async Task Celular_desinstalado_e_removido()
    {
        var token = NovoToken();
        var (_, usuarioId) = await UsuarioComCelularAsync("desinstalou@pragfy.test", token);
        factory.Push.TokensInvalidos.Add(token);

        await AvisarAsync(usuarioId, "Sua análise está pronta");
        await RodarJobAsync();

        Assert.Equal(0, await DispositivosComAsync(token));
    }

    [Fact]
    public async Task Com_o_servico_fora_do_ar_o_push_e_tentado_de_novo()
    {
        var token = NovoToken();
        var (_, usuarioId) = await UsuarioComCelularAsync("fora-do-ar@pragfy.test", token);
        await AvisarAsync(usuarioId, "Conexão com problema");

        factory.Push.ForaDoAr = true;
        try
        {
            await RodarJobAsync();
        }
        finally
        {
            factory.Push.ForaDoAr = false;
        }
        Assert.Empty(factory.Push.Para(token));

        await RodarJobAsync();
        Assert.Single(factory.Push.Para(token));
    }

    [Fact]
    public async Task Apagar_a_conta_pede_a_senha_e_leva_todos_os_dados()
    {
        var token = NovoToken();
        var (client, usuarioId) = await UsuarioComCelularAsync("apagar@pragfy.test", token);
        await AvisarAsync(usuarioId, "Aviso qualquer");

        var errada = await client.PostAsJsonAsync("/api/eu/apagar", new { senha = "nao-e-essa-senha" });
        Assert.Equal(HttpStatusCode.BadRequest, errada.StatusCode);

        var certa = await client.PostAsJsonAsync("/api/eu/apagar", new { senha = ApiCliente.Senha });
        Assert.Equal(HttpStatusCode.NoContent, certa.StatusCode);

        // O token de login antigo deixa de valer e nada do usuário sobra
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/eu")).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Id == usuarioId));
        Assert.False(await db.Notificacoes.IgnoreQueryFilters().AnyAsync(n => n.UsuarioId == usuarioId));
        Assert.Equal(0, await DispositivosComAsync(token));
    }
}
