using PragFy.Domain.Categorias;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Api.IA;
using PragFy.Api.OpenFinance;
using PragFy.Api.Plano;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

public class IAEndpointsTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private static readonly DateOnly MesPassado = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-1).AddDays(9);

    private static readonly object Diagnostico = new
    {
        vinculo = "clt", dependentes = "1", gastoGrande = "nao", outraDivida = "nao", investe = "nao",
        objetivos = new[] { "sairdividas" }, reacaoQueda = "venderia", experiencia = "nunca",
        rendaMensal = 2350m, custoDeVidaMensal = 2105m, reservaAtual = 0m,
        textoLivre = "Pago o mínimo do cartão. CPF 123.456.789-00",
    };

    private async Task<HttpClient> UsuarioComDiagnosticoAsync(string email, bool comBanco = false)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/diagnostico", Diagnostico)).StatusCode);
        if (comBanco)
        {
            var itemId = Guid.NewGuid().ToString();
            factory.OpenFinance.CenarioMaria(itemId, MesPassado);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).StatusCode);
        }
        return client;
    }

    [Fact]
    public async Task Leitura_do_diagnostico_e_salva_protegida_e_sem_o_cpf()
    {
        var client = await UsuarioComDiagnosticoAsync("leitura@pragfy.test");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/ia/leitura")).StatusCode);

        var gerada = await (await client.PostAsync("/api/ia/leitura", null)).Content.ReadFromJsonAsync<LeituraResposta>(JsonTeste.Opcoes);
        Assert.Equal("Os juros estão comendo sua renda", gerada!.Titulo);
        Assert.Equal(gerada.Resumo, (await client.GetFromJsonAsync<LeituraResposta>("/api/ia/leitura", JsonTeste.Opcoes))!.Resumo);

        // O texto livre foi junto, mas com o CPF mascarado
        Assert.Contains(factory.IA.Contextos, c => c.Contains("Pago o mínimo do cartão") && c.Contains("•••") && !c.Contains("123.456.789-00"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
        var gravados = await db.LeiturasIA.IgnoreQueryFilters().Select(l => l.ConteudoProtegido).ToListAsync();
        Assert.DoesNotContain(gravados, g => g.Contains("juros"));
    }

    [Fact]
    public async Task Economias_validadas_e_escolhidas_aumentam_o_pagamento_do_plano()
    {
        var client = await UsuarioComDiagnosticoAsync("economias@pragfy.test", comBanco: true);
        var antes = (await client.GetFromJsonAsync<PlanoResposta>("/api/plano", JsonTeste.Opcoes))!.Dividas!.PagamentoSugerido;

        var r = await client.PostAsync("/api/ia/economias", null);
        var economias = await r.Content.ReadFromJsonAsync<EconomiasResposta>(JsonTeste.Opcoes);

        // A IA sugeriu 3; o mercado (essencial) caiu e o delivery foi limitado ao gasto real
        Assert.Equal(["apostas", CatalogoCategorias.DeliveryApp], economias!.Sugestoes.Select(s => s.CategoriaId).Order());
        var delivery = economias.Sugestoes.Single(s => s.CategoriaId == CatalogoCategorias.DeliveryApp);
        Assert.Equal(delivery.ValorAtual, delivery.EconomiaMensal);
        Assert.Equal(62m, delivery.ValorAtual);

        foreach (var s in economias.Sugestoes)
            await client.PutAsJsonAsync($"/api/ia/economias/{s.Id}", new { escolhida = true });

        var depois = await client.GetFromJsonAsync<PlanoResposta>("/api/plano", JsonTeste.Opcoes);
        Assert.Equal(80m + 62m, depois!.Situacao.EconomiasEscolhidas);
        Assert.Equal(antes + 142m, depois.Dividas!.PagamentoSugerido);
    }

    [Fact]
    public async Task Sem_gastos_do_open_finance_nao_ha_economia_para_sugerir()
    {
        var client = await UsuarioComDiagnosticoAsync("sem-gastos@pragfy.test");
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/ia/economias", null)).StatusCode);
    }

    [Fact]
    public async Task Pendentes_ganham_sugestao_da_ia_mas_continuam_pendentes()
    {
        var client = await UsuarioComDiagnosticoAsync("sugestoes@pragfy.test", comBanco: true);

        // A sincronização já pediu sugestões; um novo pedido não acha nada sem sugestão
        var r = await client.PostAsync("/api/transacoes/pendentes/sugerir", null);
        Assert.Equal(0, (await r.Content.ReadFromJsonAsync<SugestoesResposta>(JsonTeste.Opcoes))!.Sugeridas);

        var pendentes = await client.GetFromJsonAsync<List<TransacaoResposta>>("/api/transacoes/pendentes", JsonTeste.Opcoes);
        Assert.Equal(2, pendentes!.Count);
        Assert.All(pendentes, p =>
        {
            Assert.Null(p.CategoriaId);
            Assert.Equal(p.Direcao == Domain.OpenFinance.Direcao.Entrada ? "bicos" : "vestuario", p.SugestaoCategoriaId);
            Assert.False(string.IsNullOrEmpty(p.SugestaoPorque));
        });
    }

    [Fact]
    public async Task Pergunte_a_ia_responde_valida_e_registra_o_uso()
    {
        var client = await UsuarioComDiagnosticoAsync("pergunta@pragfy.test");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/ia/perguntar", new { pergunta = "" })).StatusCode);
        var r = await client.PostAsJsonAsync("/api/ia/perguntar", new { pergunta = "O que é o rotativo?", sobre = "Cartão de crédito" });
        Assert.Contains("rotativo", (await r.Content.ReadFromJsonAsync<PerguntaResposta>(JsonTeste.Opcoes))!.Resposta);

        var uso = await client.GetFromJsonAsync<UsoResposta>("/api/ia/uso", JsonTeste.Opcoes);
        Assert.Equal(1, uso!.Chamadas);
        Assert.True(uso.CustoEstimadoEmDolares > 0);
    }

    [Fact]
    public async Task Analise_do_mes_sob_demanda_e_em_lote()
    {
        var client = await UsuarioComDiagnosticoAsync("analise@pragfy.test", comBanco: true);

        var gerada = await (await client.PostAsJsonAsync("/api/analises/gerar", new { mes = (string?)null })).Content.ReadFromJsonAsync<AnaliseResposta>(JsonTeste.Opcoes);
        Assert.Equal(MesPassado.ToString("yyyy-MM"), gerada!.Mes);
        Assert.Contains(factory.IA.Contextos, c => c.Contains("Mês analisado"));

        // O lote mensal: cria um pedido por usuário com diagnóstico e depois guarda e avisa
        var job = factory.Services.GetRequiredService<AnaliseMensalJob>();
        await job.CriarLoteAsync(default);
        Assert.Contains(factory.IA.UltimoLote, p => p.Contexto.Contains("Mês analisado"));
        await job.ColetarAsync(default);

        var analises = await client.GetFromJsonAsync<List<AnaliseResposta>>("/api/analises", JsonTeste.Opcoes);
        Assert.Single(analises!);   // a do lote trocou a do mesmo mês
        var avisos = await client.GetFromJsonAsync<List<NotificacaoResposta>>("/api/notificacoes", JsonTeste.Opcoes);
        Assert.Contains(avisos!, n => n.Tipo == "analise-mensal" && n.Link == "/analises");
    }

    [Fact]
    public async Task Sem_a_chave_da_ia_a_api_explica_o_que_falta()
    {
        var client = await UsuarioComDiagnosticoAsync("sem-chave@pragfy.test");
        factory.IA.Configurado = false;
        try
        {
            var config = await client.GetFromJsonAsync<Edicoes.ConfigResposta>("/api/config", JsonTeste.Opcoes);
            Assert.False(config!.IaConfigurada);
        }
        finally
        {
            factory.IA.Configurado = true;
        }
    }

    [Fact]
    public async Task Um_usuario_nao_ve_a_leitura_nem_as_economias_de_outro()
    {
        var a = await UsuarioComDiagnosticoAsync("ia-a@pragfy.test", comBanco: true);
        await a.PostAsync("/api/ia/leitura", null);
        await a.PostAsync("/api/ia/economias", null);
        var economiaDeA = (await a.GetFromJsonAsync<EconomiasResposta>("/api/ia/economias", JsonTeste.Opcoes))!.Sugestoes[0];

        var b = await ApiCliente.CriarUsuarioLogadoAsync(factory, "ia-b@pragfy.test");
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/ia/leitura")).StatusCode);
        Assert.Empty((await b.GetFromJsonAsync<EconomiasResposta>("/api/ia/economias", JsonTeste.Opcoes))!.Sugestoes);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"/api/ia/economias/{economiaDeA.Id}", new { escolhida = true })).StatusCode);
    }
}
