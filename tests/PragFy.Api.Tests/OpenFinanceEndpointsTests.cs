using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Api.OpenFinance;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Tests;

public class OpenFinanceEndpointsTests(PragFyApiFactory factory) : IClassFixture<PragFyApiFactory>
{
    private static readonly DateOnly Dia = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3);
    private static string Mes => Dia.ToString("yyyy-MM");

    /// <summary>Usuário novo, com o cenário da Maria cadastrado e sincronizado.</summary>
    private async Task<(HttpClient Client, SincronizacaoResposta Sync, string ItemId)> MariaConectadaAsync(string email)
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, email);
        var itemId = Guid.NewGuid().ToString();
        factory.OpenFinance.CenarioMaria(itemId, Dia);

        var r = await client.PostAsJsonAsync("/api/conexoes", new { itemId });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (client, (await r.Content.ReadFromJsonAsync<SincronizacaoResposta>(JsonTeste.Opcoes))!, itemId);
    }

    private static async Task<ExtratoResposta> ExtratoAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<ExtratoResposta>($"/api/transacoes?mes={Mes}", JsonTeste.Opcoes))!;

    [Fact]
    public async Task Item_novo_com_as_mesmas_contas_troca_o_item_sem_duplicar()
    {
        // O Meu Pluggy cria um item novo a cada autorização (no widget ou na renovação anual), com as mesmas contas
        var (client, _, itemAntigo) = await MariaConectadaAsync("reautorizou@pragfy.test");
        var antigo = factory.OpenFinance.Itens[itemAntigo];
        var itemNovo = Guid.NewGuid().ToString();
        var novo = new CenarioItem { Item = antigo.Item with { Id = itemNovo } };
        novo.Contas.AddRange(antigo.Contas);
        novo.Emprestimos.AddRange(antigo.Emprestimos);
        novo.Investimentos.AddRange(antigo.Investimentos);
        factory.OpenFinance.Itens[itemNovo] = novo;
        var conexaoAntes = Assert.Single((await client.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!);
        var transacoesAntes = (await ExtratoAsync(client)).Transacoes.Count;

        var r = await client.PostAsJsonAsync("/api/conexoes", new { itemId = itemNovo });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var conexao = Assert.Single((await client.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!);
        Assert.Equal((conexaoAntes.Id, itemNovo, conexaoAntes.Contas), (conexao.Id, conexao.ItemId, conexao.Contas));
        Assert.Equal(transacoesAntes, (await ExtratoAsync(client)).Transacoes.Count);

        // O item antigo não é mais desta conta no PragFy: cadastrá-lo de novo volta para ele, ainda sem duplicar
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/conexoes", new { itemId = itemAntigo })).StatusCode);
        Assert.Equal(itemAntigo, Assert.Single((await client.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!).ItemId);
    }

    [Fact]
    public async Task Evolucao_traz_so_os_meses_fechados()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "evolucao@pragfy.test");
        var itemId = Guid.NewGuid().ToString();
        var cenario = factory.OpenFinance.CenarioMaria(itemId, Dia);
        var passado = Dia.AddMonths(-1);
        cenario.Transacoes[cenario.Contas[0].Id].AddRange([
            new($"{itemId[..8]}-e1", passado, "Salário outubro", null, 1700m, Direcao.Entrada, "Salary", null, true),
            new($"{itemId[..8]}-e2", passado, "Atacarejo", null, 240m, Direcao.Saida, "Groceries", null, true),
        ]);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).StatusCode);

        var meses = (await client.GetFromJsonAsync<List<MesDaEvolucao>>("/api/evolucao?meses=6", JsonTeste.Opcoes))!;

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.All(meses, m => Assert.True(string.CompareOrdinal(m.Mes, hoje.ToString("yyyy-MM")) < 0, $"{m.Mes} ainda não fechou"));
        var mes = Assert.Single(meses, m => m.Mes == passado.ToString("yyyy-MM"));
        Assert.Equal((1700m, 240m), (mes.Receitas, mes.Despesas));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/evolucao?meses=40")).StatusCode);
    }

    [Fact]
    public async Task A_fatura_aberta_separa_fixos_e_compras_com_as_parcelas()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "fatura-of@pragfy.test");
        var itemId = Guid.NewGuid().ToString();
        var cenario = factory.OpenFinance.CenarioMaria(itemId, Dia);
        // O cartão com o fechamento informado pelo banco, e uma compra em 3 parcelas: a 2ª nesta fatura, a 3ª na próxima
        var cartao = cenario.Contas[1] with { FechamentoFatura = Dia.AddDays(10), VencimentoFatura = Dia.AddDays(17) };
        cenario.Contas[1] = cartao;
        TransacaoExterna T(string id, string descricao, decimal valor, DateOnly data) =>
            new($"{itemId[..8]}-{id}", data, descricao, descricao.ToUpperInvariant(), valor, Direcao.Saida, "Shopping", null, true);
        cenario.Transacoes[cartao.Id].AddRange([
            T("p1", "Loja Exemplo 1/3", 100m, Dia.AddMonths(-1)),
            T("p2", "Loja Exemplo 2/3", 100m, Dia),
            T("p3", "Loja Exemplo 3/3", 100m, Dia.AddMonths(1)),
        ]);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).StatusCode);

        var f = Assert.Single((await client.GetFromJsonAsync<List<FaturaDetalhada>>("/api/cartao/fatura", JsonTeste.Opcoes))!);

        Assert.Equal((Dia.AddDays(10), Dia.AddDays(17), false), (f.Fechamento, f.Vencimento, f.CicloEstimado));
        Assert.Equal(100m, f.ParcelasFuturas);
        Assert.Equal(3200m - 100m, f.FaturaAtual);
        Assert.Contains(f.Compras, c => c.Servico == "iFood" && c.Valor == 62m);
        var parcelada = Assert.Single(f.Compras, c => c.Parcelas is not null);
        Assert.Equal((2, 3, 1, 100m), (parcelada.Parcelas!.Atual, parcelada.Parcelas.Total, parcelada.Parcelas.Restantes, parcelada.Parcelas.ValorRestante));
        Assert.Equal([SituacaoParcela.Paga, SituacaoParcela.NestaFatura, SituacaoParcela.Proxima], parcelada.Parcelas.Lista.Select(p => p.Situacao));
        Assert.Equal(f.FaturaAtual - f.TotalFixos - f.TotalCompras, f.Outros);
    }

    [Fact]
    public async Task Debito_vai_para_transacoes_e_o_pagamento_abre_a_fatura_que_quitou()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("debito@pragfy.test");
        var corrente = factory.OpenFinance.Itens[itemId].Contas[0].Id;
        factory.OpenFinance.Itens[itemId].Transacoes[corrente].Add(
            new($"{itemId[..8]}-d1", Dia, "Compra no débito|BAR DA ESQUINA", null, 45m, Direcao.Saida, "Shopping", null, true, "OTHER"));
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        var extrato = await ExtratoAsync(client);
        var bar = extrato.Transacoes.Single(t => t.Descricao.Contains("BAR DA ESQUINA"));
        // O nome diz que é bar; o meio diz que saiu da conta na hora, como um Pix
        Assert.Equal((CatalogoCategorias.Restaurantes, "DEBITO", (Destino?)Destino.Transacoes), (bar.CategoriaId, bar.MeioDePagamento, bar.Destino));
        Assert.Contains(extrato.Destinos.Single(d => d.Destino == Destino.Transacoes).Categorias, c => c.CategoriaId == CatalogoCategorias.Restaurantes && c.Total == 45m);

        var pagamento = extrato.Transacoes.Single(t => t.CategoriaId == CatalogoCategorias.FaturaCartao && !t.NoCartao);
        var paga = await client.GetFromJsonAsync<FaturaDetalhada>($"/api/cartao/fatura/paga/{pagamento.Id}", JsonTeste.Opcoes);
        Assert.Equal((Dia, 900m), (paga!.PagaEm, paga.FaturaAtual));
        Assert.Equal(paga.FaturaAtual - paga.TotalFixos - paga.TotalCompras, paga.Outros);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/cartao/fatura/paga/{bar.Id}")).StatusCode);
    }

    [Fact]
    public async Task Categoria_propria_e_so_do_usuario_e_ao_apagar_a_transacao_volta_para_a_automatica()
    {
        var (client, _, _) = await MariaConectadaAsync("propria@pragfy.test");
        var nova = new { nome = "Academia", grupoId = CatalogoCategorias.Ajustavel, icone = "io:barbell-outline", cor = "#22c55e" };
        var r = await client.PostAsJsonAsync("/api/categorias", nova);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var academia = (await r.Content.ReadFromJsonAsync<Categorias.CategoriaResposta>(JsonTeste.Opcoes))!;
        Assert.StartsWith("u.ajustavel.", academia.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/categorias", nova)).StatusCode);                        // repetida
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/categorias", nova with { nome = "Lazer" })).StatusCode); // já existe no grupo
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/categorias", nova with { nome = "Outra", grupoId = "transferencias" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/categorias", nova with { nome = "Outra", icone = "bi-x" })).StatusCode);

        var catalogo = await client.GetFromJsonAsync<Categorias.CatalogoResposta>("/api/categorias", JsonTeste.Opcoes);
        Assert.Contains(catalogo!.Grupos.Single(g => g.Id == CatalogoCategorias.Ajustavel).Categorias, c => c.Id == academia.Id && c.Propria && c.Nome == "Academia");

        // Usar na transação, com "lembrar"
        var mercado = (await ExtratoAsync(client)).Transacoes.First(t => t.CategoriaId == "mercado");
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/transacoes/{mercado.Id}/categoria", new { categoriaId = academia.Id, lembrar = true })).StatusCode);
        var usada = (await ExtratoAsync(client)).Transacoes.Single(t => t.Id == mercado.Id);
        Assert.Equal((academia.Id, (Destino?)Destino.Outros), (usada.CategoriaId, usada.Destino));

        // Outro usuário não vê nem usa
        var (outro, _, _) = await MariaConectadaAsync("propria-outro@pragfy.test");
        var doOutro = await outro.GetFromJsonAsync<Categorias.CatalogoResposta>("/api/categorias", JsonTeste.Opcoes);
        Assert.DoesNotContain(doOutro!.Grupos.SelectMany(g => g.Categorias), c => c.Propria);
        var mercadoDoOutro = (await ExtratoAsync(outro)).Transacoes.First(t => t.CategoriaId == "mercado");
        Assert.Equal(HttpStatusCode.BadRequest, (await outro.PutAsJsonAsync($"/api/transacoes/{mercadoDoOutro.Id}/categoria", new { categoriaId = academia.Id, lembrar = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outro.DeleteAsync($"/api/categorias/{academia.Id}")).StatusCode);

        // Editar e apagar
        var editada = await client.PutAsJsonAsync($"/api/categorias/{academia.Id}", new { nome = "Academia e esporte", icone = "io:bicycle-outline", cor = "#16a34a" });
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        var apagada = await client.DeleteAsync($"/api/categorias/{academia.Id}");
        Assert.Equal(1, (await apagada.Content.ReadFromJsonAsync<Categorias.CategoriaApagadaResposta>(JsonTeste.Opcoes))!.Reclassificadas);
        var voltou = (await ExtratoAsync(client)).Transacoes.Single(t => t.Id == mercado.Id);
        Assert.Equal(("mercado", (OrigemCategoria?)OrigemCategoria.Agregador), (voltou.CategoriaId, voltou.OrigemCategoria));
    }

    [Fact]
    public async Task O_emprestimo_abre_com_as_parcelas_e_o_que_falta_pagar()
    {
        var (client, _, _) = await MariaConectadaAsync("divida-detalhe@pragfy.test");
        var patrimonio = await client.GetFromJsonAsync<PatrimonioResposta>("/api/patrimonio", JsonTeste.Opcoes);
        var crediario = Assert.Single(patrimonio!.Dividas, d => d.Nome == "Crediário Geladeira");

        var d = await client.GetFromJsonAsync<DividaDetalheResposta>($"/api/dividas/{crediario.Id}", JsonTeste.Opcoes);

        Assert.Equal(("Banco Horizonte", 6, 1080m), (d!.Banco, d.ParcelasRestantes, d.Saldo));
        Assert.Equal(6 * d.ParcelaMensal, d.FaltaPagar);
        Assert.Empty(d.ParcelasPagasNoExtrato);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/dividas/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Cadastrar_o_item_sincroniza_contas_transacoes_dividas_e_avisa_o_que_classificar()
    {
        var (client, sync, _) = await MariaConectadaAsync("maria-of@pragfy.test");

        Assert.Equal("Banco Horizonte", sync.Conexao.Banco);
        Assert.Equal(2, sync.Conexao.Contas);
        Assert.Equal(8, sync.TransacoesNovas);
        Assert.Equal(2, sync.Pendentes);       // só os 2 Pix de terceiros: a compra genérica vira "Outros gastos"
        Assert.Equal(3, sync.Dividas);         // crediário, cheque especial e cartão no rotativo

        var extrato = await ExtratoAsync(client);
        string? Categoria(string descricao) => extrato.Transacoes.Single(t => t.Descricao.StartsWith(descricao)).CategoriaId;
        Assert.Equal("salario", Categoria("Salário"));
        Assert.Equal("mercado", Categoria("Atacarejo"));
        Assert.Equal("apostas", Categoria("Site de apostas"));
        Assert.Equal(CatalogoCategorias.DeliveryApp, Categoria("Lanche"));   // a Pluggy diz "Food delivery"
        Assert.Equal("iFood", extrato.Transacoes.Single(t => t.Descricao.StartsWith("Lanche")).Servico);
        Assert.Null(extrato.Transacoes.Single(t => t.Descricao.StartsWith("Atacarejo")).Servico);
        Assert.Equal("fatura-cartao", Categoria("Pagamento fatura"));
        Assert.Equal("outros", Categoria("Compra deb"));

        // O que saiu da conta: o pagamento da fatura conta, em Dívidas; as compras no cartão são dívida até lá
        Assert.Equal(1850m + 250m + 250m, extrato.Entradas);
        Assert.Equal(260m + 80m + 900m, extrato.Saidas);
        var lanche = extrato.Transacoes.Single(t => t.Descricao.StartsWith("Lanche"));
        Assert.Equal((true, (Destino?)null), (lanche.NoCartao, lanche.Destino));
        Assert.Equal(Destino.Dividas, extrato.Transacoes.Single(t => t.Descricao.StartsWith("Pagamento fatura")).Destino);

        var dividas = await client.GetFromJsonAsync<List<DividaResposta>>("/api/dividas", JsonTeste.Opcoes);
        Assert.Equal(
            [TipoDivida.CartaoRotativo, TipoDivida.ChequeEspecial, TipoDivida.Financiamento],
            dividas!.Select(d => d.Tipo).Order());

        var avisos = await client.GetFromJsonAsync<List<NotificacaoResposta>>("/api/notificacoes", JsonTeste.Opcoes);
        var aviso = Assert.Single(avisos!);
        Assert.Equal("2 transações para classificar", aviso.Titulo);
        Assert.Equal("/classificar", aviso.Link);
    }

    [Fact]
    public async Task Ao_abrir_o_app_sincroniza_as_conexoes_que_nao_foram_sincronizadas_ha_pouco()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "ao-abrir@pragfy.test");
        var itemId = Guid.NewGuid().ToString();
        var cenario = factory.OpenFinance.CenarioMaria(itemId, Dia);
        var sync = (await (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).Content.ReadFromJsonAsync<SincronizacaoResposta>(JsonTeste.Opcoes))!;
        cenario.Transacoes[cenario.Contas[0].Id].Add(
            new($"{itemId[..8]}-boleto", Dia, "Pagamento de boleto", null, 1200m, Direcao.Saida, null, null, true));

        async Task<SincronizacaoGeralResposta> AbrirOAppAsync() =>
            (await (await client.PostAsync("/api/conexoes/sincronizar", null)).Content.ReadFromJsonAsync<SincronizacaoGeralResposta>(JsonTeste.Opcoes))!;

        // Acabou de sincronizar (no cadastro): não vai ao banco de novo
        Assert.Equal(new SincronizacaoGeralResposta(0, 0), await AbrirOAppAsync());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            await db.Conexoes.IgnoreQueryFilters().Where(c => c.Id == sync.Conexao.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.SincronizadoEm, DateTimeOffset.UtcNow.AddHours(-1)));
        }

        // Uma hora depois: busca de novo e traz o boleto pago
        Assert.Equal(new SincronizacaoGeralResposta(1, 1), await AbrirOAppAsync());
        Assert.Contains((await ExtratoAsync(client)).Transacoes, t => t.Descricao == "Pagamento de boleto");
    }

    [Fact]
    public async Task Sincronizar_de_novo_nao_duplica_nada()
    {
        var (client, sync, _) = await MariaConectadaAsync("idempotente@pragfy.test");

        var r = await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);
        var segunda = await r.Content.ReadFromJsonAsync<SincronizacaoResposta>(JsonTeste.Opcoes);

        Assert.Equal(0, segunda!.TransacoesNovas);
        Assert.Equal(3, segunda.Dividas);
        Assert.Equal(8, (await ExtratoAsync(client)).Transacoes.Count);
    }

    [Fact]
    public async Task Classificar_com_lembrar_vale_para_as_iguais_e_para_as_proximas()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("lembrar@pragfy.test");
        var pendentes = await client.GetFromJsonAsync<List<TransacaoResposta>>("/api/transacoes/pendentes", JsonTeste.Opcoes);
        var pix = pendentes!.First(t => t.Descricao.StartsWith("Depósito J Silva"));

        var r = await client.PutAsJsonAsync($"/api/transacoes/{pix.Id}/categoria", new { categoriaId = "bicos", lembrar = true });
        var classificacao = await r.Content.ReadFromJsonAsync<ClassificacaoResposta>(JsonTeste.Opcoes);
        Assert.Equal("bicos", classificacao!.Transacao.CategoriaId);
        Assert.Equal(1, classificacao.OutrasClassificadas);   // o outro Pix do J Silva

        // Um Pix novo do J Silva já chega classificado pela regra
        var corrente = factory.OpenFinance.Itens[itemId].Contas[0].Id;
        factory.OpenFinance.Itens[itemId].Transacoes[corrente].Add(
            new($"{itemId[..8]}-t9", Dia, "Depósito J Silva 28/11", "DEPOSITO J SILVA 28/11", 150m, Direcao.Entrada, "Transfers", null, true));
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        var extrato = await ExtratoAsync(client);
        Assert.All(extrato.Transacoes.Where(t => t.Descricao.StartsWith("Depósito J Silva")), t => Assert.Equal("bicos", t.CategoriaId));
        Assert.Equal(0, extrato.Pendentes);
    }

    [Fact]
    public async Task Sincronizar_reclassifica_o_historico_fora_da_janela()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "historico@pragfy.test");
        var itemId = Guid.NewGuid().ToString();
        var cenario = factory.OpenFinance.CenarioMaria(itemId, Dia);
        var idAntiga = $"{itemId[..8]}-v1";
        cenario.Transacoes[cenario.Contas[0].Id].Add(
            new(idAntiga, Dia.AddDays(-90), "Aplicação RDB", "APLICACAO RDB", 500m, Direcao.Saida, "Investments", null, true));
        var sync = (await (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).Content.ReadFromJsonAsync<SincronizacaoResposta>(JsonTeste.Opcoes))!;

        // Como se ela tivesse chegado numa versão antiga do PragFy, que não reconhecia a aplicação
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            await db.Transacoes.IgnoreQueryFilters().Where(t => t.IdExterno == idAntiga)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoriaId, (string?)null).SetProperty(t => t.OrigemCategoria, (OrigemCategoria?)null));
        }

        // A segunda sincronização só busca os últimos dias no banco, mas reaplica as regras em tudo
        var r = await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);
        Assert.Equal(2, (await r.Content.ReadFromJsonAsync<SincronizacaoResposta>(JsonTeste.Opcoes))!.Pendentes);
        var pendentes = await client.GetFromJsonAsync<List<TransacaoResposta>>("/api/transacoes/pendentes", JsonTeste.Opcoes);
        Assert.All(pendentes!, p => Assert.StartsWith("Depósito J Silva", p.Descricao));
    }

    [Fact]
    public async Task Pix_para_pessoa_ja_chega_classificado_com_o_nome_dela()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("pix-pessoa@pragfy.test");
        var corrente = factory.OpenFinance.Itens[itemId].Contas[0].Id;
        factory.OpenFinance.Itens[itemId].Transacoes[corrente].Add(
            new($"{itemId[..8]}-p1", Dia, "Transferência enviada pelo Pix|ANA PAULA DE SOUZA", null, 80m, Direcao.Saida, "Transfers", null, true));
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        var pix = (await ExtratoAsync(client)).Transacoes.Single(t => t.Descricao.Contains("Ana Paula"));
        Assert.Equal("Ana Paula de Souza", pix.Descricao);   // só o nome: o Pix aparece na seção
        Assert.Equal(CatalogoCategorias.PixSaida, pix.CategoriaId);
        Assert.Equal((TransferenciaEntrePessoas.Pix, "Ana Paula de Souza"), (pix.MeioDePagamento, pix.Contraparte));
        Assert.Equal(Destino.Transacoes, pix.Destino);
    }

    [Fact]
    public async Task O_dinheiro_do_emprestimo_entra_no_mes_e_o_banco_informa_o_contrato()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("emprestimo-entrada@pragfy.test");
        var item = factory.OpenFinance.Itens[itemId];
        item.Transacoes[item.Contas[0].Id].Add(new($"{itemId[..8]}-e1", Dia, "Crédito em conta", null, 9700m, Direcao.Entrada, "Transfer - PIX", null, true));
        item.Emprestimos.Add(new($"{itemId[..8]}-emp", "Crédito pessoal", "LOAN", 10000m, 0.03m, 24, Dia, 10000m));
        var antes = await ExtratoAsync(client);

        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        var extrato = await ExtratoAsync(client);
        Assert.Equal(CatalogoCategorias.EmprestimoRecebido, extrato.Transacoes.Single(t => t.Valor == 9700m).CategoriaId);
        Assert.Equal(antes.Entradas + 9700m, extrato.Entradas);
        Assert.Contains(extrato.EntradasPorCategoria, c => c.CategoriaId == CatalogoCategorias.EmprestimoRecebido && c.Total == 9700m);
    }

    [Fact]
    public async Task Parcela_futura_aparece_prevista_e_fica_fora_do_saiu()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("parcela@pragfy.test");
        var futura = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(20);
        var corrente = factory.OpenFinance.Itens[itemId].Contas[0].Id;
        factory.OpenFinance.Itens[itemId].Transacoes[corrente].Add(
            new($"{itemId[..8]}-f1", futura, "Mercadolivre*Mercadol 6/10", null, 106.90m, Direcao.Saida, "Shopping", null, true));
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        var extrato = (await client.GetFromJsonAsync<ExtratoResposta>($"/api/transacoes?mes={futura:yyyy-MM}", JsonTeste.Opcoes))!;
        var parcela = extrato.Transacoes.Single(t => t.Descricao.StartsWith("Mercadolivre"));
        Assert.True(parcela.Prevista);
        Assert.Equal(106.90m, extrato.SaidasPrevistas);
        Assert.Equal(extrato.Transacoes.Where(t => !t.Prevista && t.Direcao == Direcao.Saida && t.Destino is not null).Sum(t => t.Valor), extrato.Saidas);
    }

    [Fact]
    public async Task Da_para_trocar_a_categoria_de_uma_transacao_ja_classificada()
    {
        var (client, _, _) = await MariaConectadaAsync("trocar@pragfy.test");
        var mercado = (await ExtratoAsync(client)).Transacoes.First(t => t.CategoriaId == "mercado");

        var detalhe = await client.GetFromJsonAsync<TransacaoDetalheResposta>($"/api/transacoes/{mercado.Id}", JsonTeste.Opcoes);
        Assert.Equal(mercado.Id, detalhe!.Transacao.Id);

        var r = await client.PutAsJsonAsync($"/api/transacoes/{mercado.Id}/categoria", new { categoriaId = "delivery", lembrar = true });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var trocada = (await ExtratoAsync(client)).Transacoes.Single(t => t.Id == mercado.Id);
        Assert.Equal(("delivery", OrigemCategoria.Usuario), (trocada.CategoriaId, trocada.OrigemCategoria));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/transacoes/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Caixinhas_aparecem_com_o_saldo_e_o_guardado_no_mes()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("caixinha@pragfy.test");
        var cenario = factory.OpenFinance.Itens[itemId];
        cenario.Investimentos.Add(new($"{itemId[..8]}-v1", "Caixinha Reserva", "FIXED_INCOME", "CDB", 10095.30m, true));
        cenario.Investimentos.Add(new($"{itemId[..8]}-v2", "Caixinha antiga", "FIXED_INCOME", "CDB", 0m, false));
        var corrente = cenario.Contas[0].Id;
        cenario.Transacoes[corrente].Add(new($"{itemId[..8]}-a1", Dia, "Aplicação RDB", null, 1000m, Direcao.Saida, "Investments", null, true));
        cenario.Transacoes[corrente].Add(new($"{itemId[..8]}-a2", Dia, "Resgate RDB", null, 300m, Direcao.Entrada, "Investments", null, true));
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        var investimentos = await client.GetFromJsonAsync<List<InvestimentoResposta>>("/api/investimentos", JsonTeste.Opcoes);
        var caixinha = Assert.Single(investimentos!);   // a resgatada por inteiro não aparece
        Assert.Equal(("Caixinha Reserva", 10095.30m), (caixinha.Nome, caixinha.Saldo));
        Assert.Equal(700m, (await ExtratoAsync(client)).Guardado);

        // Resgatou tudo: some na próxima sincronização
        cenario.Investimentos.Clear();
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);
        Assert.Empty((await client.GetFromJsonAsync<List<InvestimentoResposta>>("/api/investimentos", JsonTeste.Opcoes))!);
    }

    [Fact]
    public async Task Banco_sem_investimentos_liberados_nao_impede_a_sincronizacao()
    {
        var (client, sync, _) = await MariaConectadaAsync("sem-investimentos@pragfy.test");
        factory.OpenFinance.InvestimentosRecusados = true;
        try
        {
            var r = await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }
        finally
        {
            factory.OpenFinance.InvestimentosRecusados = false;
        }
    }

    [Fact]
    public async Task Pix_de_outra_conta_sua_conta_como_entrada_ate_a_saida_aparecer_em_outro_banco_conectado()
    {
        var (client, sync, itemId) = await MariaConectadaAsync("outra-conta@pragfy.test");
        var cenario = factory.OpenFinance.Itens[itemId];
        var p = itemId[..8];
        cenario.Transacoes[$"{p}-corrente"].Add(new($"{p}-t7", Dia, "Transferência Recebida|Maria Souza", null, 3000m, Direcao.Entrada,
            "Same person transfer", null, true, MeioDePagamento: TransferenciaEntrePessoas.Pix));
        var antes = (await ExtratoAsync(client)).Entradas;

        // Só um banco conectado: o dinheiro veio de fora do PragFy (o salário repassado de outro banco) e é entrada
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);
        var extrato = await ExtratoAsync(client);
        Assert.Equal(CatalogoCategorias.PixEntrada, extrato.Transacoes.Single(t => t.Valor == 3000m).CategoriaId);
        Assert.Equal(antes + 3000m, extrato.Entradas);

        // O outro banco conectado mostra a saída: o dinheiro só mudou de lugar
        var outroItem = Guid.NewGuid().ToString();
        var q = outroItem[..8];
        var outro = new CenarioItem { Item = new ItemExterno(outroItem, "Banco Aurora", null, "UPDATED", "SUCCESS", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMonths(11)) };
        outro.Contas.Add(new ContaExterna($"{q}-corrente", TipoConta.Corrente, "Conta", "9-9", 100m, null, null, null));
        outro.Transacoes[$"{q}-corrente"] = [new($"{q}-s1", Dia.AddDays(-1), "Transferência enviada pelo Pix|Maria Souza", null, 3000m, Direcao.Saida,
            "Same person transfer", null, true, MeioDePagamento: TransferenciaEntrePessoas.Pix)];
        factory.OpenFinance.Itens[outroItem] = outro;
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/conexoes", new { itemId = outroItem })).StatusCode);

        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);
        extrato = await ExtratoAsync(client);
        Assert.Equal(CatalogoCategorias.EntreContas, extrato.Transacoes.Single(t => t.Valor == 3000m && t.Direcao == Direcao.Entrada).CategoriaId);
        Assert.Equal(antes, extrato.Entradas);
    }

    [Fact]
    public async Task Classificar_a_ultima_pendente_encerra_o_aviso()
    {
        var (client, _, _) = await MariaConectadaAsync("aviso@pragfy.test");
        var pendentes = await client.GetFromJsonAsync<List<TransacaoResposta>>("/api/transacoes/pendentes", JsonTeste.Opcoes);

        foreach (var t in pendentes!)
            await client.PutAsJsonAsync($"/api/transacoes/{t.Id}/categoria",
                new { categoriaId = t.Direcao == Direcao.Entrada ? "bicos" : "vestuario", lembrar = false });

        var avisos = await client.GetFromJsonAsync<List<NotificacaoResposta>>("/api/notificacoes", JsonTeste.Opcoes);
        Assert.All(avisos!, n => Assert.True(n.Lida));
    }

    [Fact]
    public async Task Aviso_a_classificar_sem_nada_pendente_some_sozinho()
    {
        var (client, sync, _) = await MariaConectadaAsync("aviso-sozinho@pragfy.test");
        var pendentes = await client.GetFromJsonAsync<List<TransacaoResposta>>("/api/transacoes/pendentes", JsonTeste.Opcoes);
        foreach (var t in pendentes!)
            await client.PutAsJsonAsync($"/api/transacoes/{t.Id}/categoria",
                new { categoriaId = t.Direcao == Direcao.Entrada ? "bicos" : "vestuario", lembrar = false });

        // O aviso ficou sem ler, por exemplo por uma sincronização que terminou depois da última classificação
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PragFyDbContext>();
            var dono = await db.Conexoes.IgnoreQueryFilters().Where(c => c.Id == sync.Conexao.Id).Select(c => c.UsuarioId).SingleAsync();
            await db.Notificacoes.IgnoreQueryFilters().Where(n => n.UsuarioId == dono && n.Tipo == Notificacao.TipoAClassificar)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.LidaEm, (DateTimeOffset?)null));
        }

        // Nada para classificar: o Início não mostra mais o aviso
        var avisos = await client.GetFromJsonAsync<List<NotificacaoResposta>>("/api/notificacoes", JsonTeste.Opcoes);
        Assert.Contains(avisos!, n => n.Tipo == Notificacao.TipoAClassificar);
        Assert.All(avisos!, n => Assert.True(n.Lida));
    }

    [Fact]
    public async Task Escolha_do_usuario_sobrevive_a_sincronizacao()
    {
        var (client, sync, _) = await MariaConectadaAsync("escolha@pragfy.test");
        var atacarejo = (await ExtratoAsync(client)).Transacoes.Single(t => t.Descricao == "Atacarejo");

        await client.PutAsJsonAsync($"/api/transacoes/{atacarejo.Id}/categoria", new { categoriaId = "outros", lembrar = false });
        await client.PostAsync($"/api/conexoes/{sync.Conexao.Id}/sincronizar", null);

        Assert.Equal("outros", (await ExtratoAsync(client)).Transacoes.Single(t => t.Id == atacarejo.Id).CategoriaId);
    }

    [Fact]
    public async Task Categoria_que_nao_combina_com_o_sentido_e_recusada()
    {
        var (client, _, _) = await MariaConectadaAsync("sentido@pragfy.test");
        var salario = (await ExtratoAsync(client)).Transacoes.Single(t => t.Descricao.StartsWith("Salário"));

        var r = await client.PutAsJsonAsync($"/api/transacoes/{salario.Id}/categoria", new { categoriaId = "mercado", lembrar = false });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task ItemId_invalido_inexistente_ou_repetido_e_recusado()
    {
        var (client, _, itemId) = await MariaConectadaAsync("validacao@pragfy.test");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/conexoes", new { itemId = "nao-e-um-id" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/conexoes", new { itemId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/conexoes", new { itemId })).StatusCode);
    }

    [Fact]
    public async Task O_itemId_de_outra_conta_e_recusado_e_nao_abre_os_dados_dela()
    {
        var (a, _, itemDeA) = await MariaConectadaAsync("item-a@pragfy.test");
        var b = await ApiCliente.CriarUsuarioLogadoAsync(factory, "item-b@pragfy.test");

        var r = await b.PostAsJsonAsync("/api/conexoes", new { itemId = itemDeA });

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("outra conta", (await r.Content.ReadFromJsonAsync<ProblemDetails>(JsonTeste.Opcoes))!.Detail);
        Assert.Empty((await b.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!);
        Assert.Empty((await ExtratoAsync(b)).Transacoes);
        // A conta dona continua com o banco
        Assert.Single((await a.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!);
    }

    [Fact]
    public async Task Um_usuario_nunca_ve_nem_mexe_nos_dados_bancarios_de_outro()
    {
        var (a, syncA, _) = await MariaConectadaAsync("dono-a@pragfy.test");
        var b = await ApiCliente.CriarUsuarioLogadoAsync(factory, "dono-b@pragfy.test");
        var transacaoDeA = (await ExtratoAsync(a)).Transacoes[0];

        Assert.Empty((await b.GetFromJsonAsync<List<ConexaoResposta>>("/api/conexoes", JsonTeste.Opcoes))!);
        Assert.Empty((await ExtratoAsync(b)).Transacoes);
        Assert.Empty((await b.GetFromJsonAsync<List<DividaResposta>>("/api/dividas", JsonTeste.Opcoes))!);
        Assert.Empty((await b.GetFromJsonAsync<List<NotificacaoResposta>>("/api/notificacoes", JsonTeste.Opcoes))!);
        Assert.Equal(HttpStatusCode.NotFound,
            (await b.PutAsJsonAsync($"/api/transacoes/{transacaoDeA.Id}/categoria", new { categoriaId = "outros", lembrar = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsync($"/api/conexoes/{syncA.Conexao.Id}/sincronizar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/api/conexoes/{syncA.Conexao.Id}")).StatusCode);
    }

    [Fact]
    public async Task Remover_a_conexao_apaga_os_dados_que_vieram_dela()
    {
        var (client, sync, _) = await MariaConectadaAsync("remover@pragfy.test");

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/conexoes/{sync.Conexao.Id}")).StatusCode);

        Assert.Empty((await ExtratoAsync(client)).Transacoes);
        Assert.Empty((await client.GetFromJsonAsync<List<ContaResposta>>("/api/contas", JsonTeste.Opcoes))!);
        Assert.Empty((await client.GetFromJsonAsync<List<DividaResposta>>("/api/dividas", JsonTeste.Opcoes))!);
    }

    [Fact]
    public async Task Sem_credenciais_do_meu_pluggy_a_api_explica_o_que_falta()
    {
        var client = await ApiCliente.CriarUsuarioLogadoAsync(factory, "sem-credenciais@pragfy.test");
        factory.OpenFinance.Configurado = false;
        try
        {
            var r = await client.PostAsJsonAsync("/api/conexoes", new { itemId = Guid.NewGuid() });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
            Assert.Contains("credenciais do Meu Pluggy", await r.Content.ReadAsStringAsync());
        }
        finally
        {
            factory.OpenFinance.Configurado = true;
        }
    }
}
