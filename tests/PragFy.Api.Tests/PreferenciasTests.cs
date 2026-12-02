using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Api.IA;
using PragFy.Api.Identidade;
using PragFy.Api.Notificacoes;
using PragFy.Api.OpenFinance;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

/// <summary>IA e push são preferências de cada usuário, e a API respeita as duas (não só o app).</summary>
public class PreferenciasTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private static readonly DateOnly MesPassado = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-1).AddDays(9);

    private static readonly object Diagnostico = new
    {
        vinculo = "clt", dependentes = "1", gastoGrande = "nao", outraDivida = "nao", investe = "nao",
        objetivos = new[] { "sairdividas" }, reacaoQueda = "venderia", experiencia = "nunca",
        rendaMensal = 2350m, custoDeVidaMensal = 2105m, reservaAtual = 0m, textoLivre = (string?)null,
    };

    private async Task<(HttpClient Client, string UsuarioId)> UsuarioComDiagnosticoAsync(string email)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/diagnostico", Diagnostico)).StatusCode);
        return (client, (await EuAsync(client)).Id);
    }

    private static async Task<EuResposta> EuAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<EuResposta>("/api/eu", JsonTeste.Opcoes))!;

    private static async Task MudarAsync(HttpClient client, object preferencias) =>
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/eu/preferencias", preferencias)).StatusCode);

    [Fact]
    public async Task Preferencias_comecam_ligadas_e_so_mudam_os_campos_enviados()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "preferencias@pragfy.test");
        Assert.Equal(new Preferencias(true, true), (await EuAsync(client)).Preferencias);

        await MudarAsync(client, new { iaAtivada = false });
        Assert.Equal(new Preferencias(false, true), (await EuAsync(client)).Preferencias);

        await MudarAsync(client, new { notificacoesAtivadas = false });
        Assert.Equal(new Preferencias(false, false), (await EuAsync(client)).Preferencias);

        await MudarAsync(client, new { });
        Assert.Equal(new Preferencias(false, false), (await EuAsync(client)).Preferencias);

        await MudarAsync(client, new { iaAtivada = true, notificacoesAtivadas = true });
        Assert.Equal(new Preferencias(true, true), (await EuAsync(client)).Preferencias);

        var anonimo = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PutAsJsonAsync("/api/eu/preferencias", new { iaAtivada = false })).StatusCode);
    }

    [Fact]
    public async Task Com_a_ia_desligada_as_rotas_da_ia_devolvem_403_e_nada_vai_para_a_ia()
    {
        var (client, usuarioId) = await UsuarioComDiagnosticoAsync("ia-desligada@pragfy.test");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/ia/leitura", null)).StatusCode);
        await MudarAsync(client, new { iaAtivada = false });

        (string Rota, object? Corpo)[] rotas =
        [
            ("/api/ia/leitura", null),
            ("/api/ia/economias", null),
            ("/api/transacoes/pendentes/sugerir", null),
            ("/api/ia/perguntar", new { pergunta = "O que é o rotativo?" }),
            ("/api/analises/gerar", new { mes = (string?)null }),
        ];
        foreach (var (rota, corpo) in rotas)
        {
            var r = corpo is null ? await client.PostAsync(rota, null) : await client.PostAsJsonAsync(rota, corpo);
            Assert.True(r.StatusCode == HttpStatusCode.Forbidden, $"{rota} devolveu {r.StatusCode}");
            var problema = await r.Content.ReadFromJsonAsync<ProblemDetails>(JsonTeste.Opcoes);
            Assert.Equal("A IA está desligada nas suas configurações.", problema!.Detail);
        }

        // Só a leitura feita antes de desligar foi para a IA, e ela continua guardada
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            Assert.Equal(1, await db.UsosIA.IgnoreQueryFilters().CountAsync(u => u.UsuarioId == usuarioId));
        }
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ia/leitura")).StatusCode);

        // Religada, volta a funcionar
        await MudarAsync(client, new { iaAtivada = true });
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/ia/perguntar", new { pergunta = "O que é o rotativo?" })).StatusCode);
    }

    [Fact]
    public async Task Com_a_ia_desligada_a_sincronizacao_nao_sugere_categorias()
    {
        var (client, usuarioId) = await UsuarioComDiagnosticoAsync("sync-sem-ia@pragfy.test");
        await MudarAsync(client, new { iaAtivada = false });

        // Conectar o banco sincroniza na hora (rota)...
        var itemId = Guid.NewGuid().ToString();
        factory.OpenFinance.CenarioMaria(itemId, MesPassado);
        var criada = await client.PostAsJsonAsync("/api/conexoes", new { itemId });
        Assert.Equal(HttpStatusCode.Created, criada.StatusCode);
        var conexao = (await criada.Content.ReadFromJsonAsync<SincronizacaoResposta>(JsonTeste.Opcoes))!;
        Assert.True(conexao.Pendentes > 0);

        // ...e o job diário sincroniza de novo
        await factory.Services.GetRequiredService<SincronizacaoJob>().SincronizarConexaoAsync(usuarioId, conexao.Conexao.Id, default);

        var pendentes = await client.GetFromJsonAsync<List<TransacaoResposta>>("/api/transacoes/pendentes", JsonTeste.Opcoes);
        Assert.NotEmpty(pendentes!);
        Assert.All(pendentes!, p => Assert.Null(p.SugestaoCategoriaId));
    }

    [Fact]
    public async Task Analise_mensal_em_lote_pula_quem_desligou_a_ia()
    {
        var (_, ligada) = await UsuarioComDiagnosticoAsync("lote-ligada@pragfy.test");
        var (desligou, desligada) = await UsuarioComDiagnosticoAsync("lote-desligada@pragfy.test");
        await MudarAsync(desligou, new { iaAtivada = false });

        await factory.Services.GetRequiredService<AnaliseMensalJob>().CriarLoteAsync(default);

        Assert.Contains(factory.IA.UltimoLote, p => p.Id == ligada);
        Assert.DoesNotContain(factory.IA.UltimoLote, p => p.Id == desligada);
    }

    [Fact]
    public async Task Com_as_notificacoes_desligadas_o_aviso_fica_so_no_app()
    {
        var token = $"ExponentPushToken[{Guid.NewGuid():N}]";
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "sem-push@pragfy.test");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/dispositivos", new { token, plataforma = "android" })).StatusCode);
        var usuarioId = (await EuAsync(client)).Id;
        await MudarAsync(client, new { notificacoesAtivadas = false });

        await AvisarAsync(usuarioId, "Aviso com o push desligado");
        await RodarJobAsync();

        // Nada foi para o celular, mas o aviso foi marcado: não acumula para quando religar
        Assert.Empty(factory.Push.Para(token));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            Assert.False(await db.Notificacoes.IgnoreQueryFilters().AnyAsync(n => n.UsuarioId == usuarioId && n.PushEnviadoEm == null));
        }
        var avisos = await client.GetFromJsonAsync<List<NotificacaoResposta>>("/api/notificacoes", JsonTeste.Opcoes);
        Assert.Contains(avisos!, n => n.Titulo == "Aviso com o push desligado");

        await MudarAsync(client, new { notificacoesAtivadas = true });
        await AvisarAsync(usuarioId, "Aviso com o push ligado");
        await RodarJobAsync();
        Assert.Equal(["Aviso com o push ligado"], factory.Push.Para(token).Select(m => m.Titulo));
    }

    private async Task AvisarAsync(string usuarioId, string titulo)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
        db.Notificacoes.Add(Notificacao.Criar(usuarioId, Notificacao.TipoAClassificar, titulo, "Toque para ver.", "/classificar", DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }

    private Task RodarJobAsync() => factory.Services.GetRequiredService<EnvioDePushJob>().EnviarPendentesAsync(CancellationToken.None);
}
