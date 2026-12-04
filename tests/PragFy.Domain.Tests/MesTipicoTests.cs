using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;

namespace PragFy.Domain.Tests;

public class MesTipicoTests
{
    private static readonly IReadOnlyList<DateOnly> SeisMeses =
        AnaliseDePadroes.MesesCompletos(new DateOnly(2026, 12, 3), 6, null);   // junho a novembro

    private static Transacao T(string descricao, Direcao direcao, decimal valor, string categoria, int mes, int dia = 10) =>
        CategorizacaoTests.Transacao(descricao, direcao, null, valor, categoria, new DateOnly(2026, mes, dia));

    /// <summary>Um lançamento por mês, de junho (6) a novembro (11).</summary>
    private static IEnumerable<Transacao> TodoMes(string descricao, Direcao direcao, string categoria, params decimal[] valores) =>
        valores.Select((v, i) => v > 0 ? T(descricao, direcao, v, categoria, 6 + i) : null).OfType<Transacao>();

    [Fact]
    public void Meses_analisados_sao_os_ultimos_completos_desde_o_primeiro_dado()
    {
        Assert.Equal([new(2026, 6, 1), new(2026, 7, 1), new(2026, 8, 1), new(2026, 9, 1), new(2026, 10, 1), new(2026, 11, 1)], SeisMeses);
        Assert.Equal([new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1)],
            AnaliseDePadroes.MesesCompletos(new DateOnly(2026, 12, 3), 6, new DateOnly(2026, 10, 15)));
    }

    [Fact]
    public void Salario_transferido_de_outra_conta_e_fixo_e_o_mes_com_ferias_fica_fora_do_padrao()
    {
        var perfil = AnaliseDePadroes.Analisar(
            TodoMes("Transferência Recebida|MARCOS VIEIRA LIMA", Direcao.Entrada, "salario", 4100, 4150, 4100, 4200, 4100, 9100), SeisMeses);

        var salario = Assert.Single(perfil.Fixos);
        // Mediana 4125; novembro passa de 1,5× e entra só com a mediana
        Assert.Equal(decimal.Round((4100m + 4150 + 4100 + 4200 + 4100 + 4125) / 6, 2), salario.ValorTipico);
        Assert.Equal(6, salario.MesesPresentes);
        Assert.Equal(salario.ValorTipico, perfil.RendaFixa);
        var fora = Assert.Single(perfil.ForaDoPadrao);
        Assert.Equal((new DateOnly(2026, 11, 1), 9100m - 4125), (fora.Mes, fora.Valor));
    }

    [Fact]
    public void Conta_que_falha_um_mes_ou_outro_continua_fixa_e_fica_diluida()
    {
        var perfil = AnaliseDePadroes.Analisar(TodoMes("Plano de saúde", Direcao.Saida, "saude", 200, 0, 200, 200, 0, 200), SeisMeses);

        var plano = Assert.Single(perfil.Fixos);
        Assert.Equal(decimal.Round(800m / 6, 2), plano.ValorTipico);
        Assert.Equal(plano.ValorTipico, perfil.GastoFixo);
    }

    [Fact]
    public void Repasse_grande_para_quem_recebe_todo_mes_fica_fora_do_padrao()
    {
        var pix = TodoMes("Transferência enviada pelo Pix|Rosana Teixeira", Direcao.Saida, CatalogoCategorias.PixSaida, 30000, 0, 900, 900, 900, 900)
            .Append(T("Transferência enviada pelo Pix|ROSANA TEIXEIRA", Direcao.Saida, 14000, CatalogoCategorias.PixSaida, 10, 30));   // mesma pessoa, outro texto

        var perfil = AnaliseDePadroes.Analisar(pix, SeisMeses);

        var rosana = Assert.Single(perfil.Fixos);
        Assert.Equal(750m, rosana.ValorTipico);                  // 900 em 5 dos 6 meses
        Assert.Equal([29100m, 14000m], perfil.ForaDoPadrao.Select(f => f.Valor));
        Assert.Equal(750m, perfil.CustoDeVida);
    }

    [Fact]
    public void Gasto_variavel_usa_o_mes_tipico_e_um_gasto_unico_enorme_fica_de_fora()
    {
        var mercados = Enumerable.Range(6, 6).Select(m => T($"Mercado {(char)('A' + m)}", Direcao.Saida, 500, "mercado", m));
        var unico = T("Transferência enviada pelo Pix|Pedro Henrique da Costa", Direcao.Saida, 20000, CatalogoCategorias.PixSaida, 10);

        var perfil = AnaliseDePadroes.Analisar(mercados.Append(unico), SeisMeses);

        Assert.Empty(perfil.Fixos);
        Assert.Equal(500m, perfil.GastoVariavelTipico);
        var fora = Assert.Single(perfil.ForaDoPadrao);
        Assert.Equal((new DateOnly(2026, 10, 1), 20000m), (fora.Mes, fora.Valor));
        Assert.Contains("Pedro Henrique da Costa", fora.Nome);
    }

    [Fact]
    public void Gasto_que_so_aparece_num_mes_e_esporadico()
    {
        var perfil = AnaliseDePadroes.Analisar([T("Loja de móveis", Direcao.Saida, 2400, "outros", 8)], SeisMeses);

        Assert.Equal(0m, perfil.GastoVariavelTipico);
        Assert.Equal(("Loja de móveis", 2400m), (Assert.Single(perfil.ForaDoPadrao).Nome, perfil.ForaDoPadrao[0].Valor));
    }

    [Fact]
    public void Renda_extra_e_transferencias_ficam_fora_do_mes_tipico()
    {
        var transacoes = TodoMes("Salário", Direcao.Entrada, "salario", 3000, 3000, 3000, 3000, 3000, 3000)
            .Append(T("Saque Aniversário FGTS", Direcao.Entrada, 4000, CatalogoCategorias.Fgts, 11, 3))
            .Append(T("Pagamento de férias", Direcao.Entrada, 5000, CatalogoCategorias.Ferias, 11, 30))
            .Concat(TodoMes("Aplicação RDB", Direcao.Saida, CatalogoCategorias.Investimentos, 1000, 1000, 1000, 1000, 1000, 1000));

        var perfil = AnaliseDePadroes.Analisar(transacoes, SeisMeses);

        Assert.Equal(3000m, perfil.Renda);
        Assert.Equal(0m, perfil.CustoDeVida);
        Assert.Equal([5000m, 4000m], perfil.RendaExtra.Select(r => r.Valor));
        Assert.Empty(perfil.ForaDoPadrao);
    }

    [Fact]
    public void O_cartao_conta_pelo_pagamento_da_fatura_e_segue_separando_os_fixos_da_fatura()
    {
        DateOnly Dia(int mes) => new(2026, mes, 15);
        var cartao = Enumerable.Range(6, 6).SelectMany(m => new[]
        {
            CategorizacaoTests.Transacao("NETFLIX.COM", Direcao.Saida, null, 44.90m, CatalogoCategorias.Streaming, Dia(m), noCartao: true),
            CategorizacaoTests.Transacao("ANTHROPIC* CLAUDE SUB", Direcao.Saida, null, 110m, CatalogoCategorias.AppsEJogos, Dia(m), noCartao: true),
            CategorizacaoTests.Transacao("Pagamento recebido", Direcao.Entrada, null, 600m, CatalogoCategorias.FaturaCartao, Dia(m), noCartao: true),
        }).Append(CategorizacaoTests.Transacao("LOJA EXEMPLO", Direcao.Saida, null, 300m, "outros", Dia(9), noCartao: true));
        var transacoes = TodoMes("Pagamento de fatura", Direcao.Saida, CatalogoCategorias.FaturaCartao, 600, 600, 600, 600, 600, 600)
            .Concat(cartao).ToList();

        var perfil = AnaliseDePadroes.Analisar(transacoes, SeisMeses);

        // O que sai da conta é o pagamento da fatura, em Dívidas; as compras no cartão não contam de novo
        Assert.Equal(600m, perfil.CustoDeVida);
        Assert.Equal([CatalogoCategorias.FaturaCartao], perfil.Fixos.Select(f => f.CategoriaId));
        Assert.Equal(600m, perfil.Destinos.Single(d => d.Destino == Destino.Dividas).Total);
        Assert.Equal(0m, perfil.Destinos.Single(d => d.Destino == Destino.Servicos).Total);
        // Mas a fatura ainda sabe o que se repete todo mês no cartão
        Assert.Equal(Natureza.Fixo, perfil.Natureza(transacoes.First(t => t.Descricao == "ANTHROPIC* CLAUDE SUB")));
        Assert.Equal(Natureza.Variavel, perfil.Natureza(transacoes.First(t => t.Descricao == "LOJA EXEMPLO")));
        Assert.Null(perfil.Natureza(transacoes.First(t => t.Descricao == "Pagamento recebido")));
    }

    [Fact]
    public void Parcela_de_divida_que_se_repete_vai_para_as_parcelas()
    {
        var perfil = AnaliseDePadroes.Analisar(TodoMes("Parcela Paga | Empréstimo", Direcao.Saida, "parcelas", 0, 0, 1076.12m, 1076.12m, 1076.12m, 1076.12m), SeisMeses);

        Assert.Equal(decimal.Round(4 * 1076.12m / 6, 2), perfil.ParcelasTipicas);
        Assert.Equal(0m, perfil.GastoFixo);
    }

    [Fact]
    public void Escolha_do_usuario_vence_o_que_o_historico_diz()
    {
        var academia = TodoMes("Academia", Direcao.Saida, "saude", 0, 0, 0, 0, 120, 120);       // começou agora: só 2 meses
        var lanches = TodoMes("Lanchonete", Direcao.Saida, "delivery", 80, 90, 70, 85, 75, 80);  // todo mês, mas é variável
        var regras = new Dictionary<(Direcao, string), NaturezaDoGrupo>
        {
            [(Direcao.Saida, "academia")] = NaturezaDoGrupo.Fixo,
            [(Direcao.Saida, "lanchonete")] = NaturezaDoGrupo.Variavel,
        };

        var perfil = AnaliseDePadroes.Analisar(academia.Concat(lanches), SeisMeses, regras);

        Assert.Equal(["Academia"], perfil.Fixos.Select(f => f.Nome));
        Assert.Equal(80m, perfil.GastoVariavelTipico);
    }

    [Fact]
    public void So_desta_vez_fica_fora_do_padrao()
    {
        var conserto = T("Oficina mecânica", Direcao.Saida, 1800, "transporte", 9);
        conserto.MarcarSoDestaVez(true);

        var perfil = AnaliseDePadroes.Analisar([conserto], SeisMeses);

        Assert.Equal(0m, perfil.CustoDeVida);
        Assert.Equal(1800m, Assert.Single(perfil.ForaDoPadrao).Valor);
        Assert.Equal(Natureza.ForaDoPadrao, perfil.Natureza(conserto));
    }

    [Fact]
    public void Com_menos_de_tres_meses_e_a_media_simples()
    {
        var meses = AnaliseDePadroes.MesesCompletos(new DateOnly(2026, 12, 3), 6, new DateOnly(2026, 10, 2));
        var transacoes = new[]
        {
            T("Salário", Direcao.Entrada, 3000, "salario", 10), T("Salário", Direcao.Entrada, 3200, "salario", 11),
            T("Mercado", Direcao.Saida, 400, "mercado", 10), T("Mercado", Direcao.Saida, 600, "mercado", 11),
        };

        var perfil = AnaliseDePadroes.Analisar(transacoes, meses);

        Assert.False(perfil.PorPadroes);
        Assert.Empty(perfil.Fixos);
        Assert.Equal((3100m, 500m), (perfil.Renda, perfil.CustoDeVida));
    }

    [Fact]
    public void Diz_a_natureza_de_cada_transacao()
    {
        var aluguel = TodoMes("Aluguel", Direcao.Saida, "moradia", 1000, 1000, 1000, 1000, 1000, 1000).ToList();
        var perfil = AnaliseDePadroes.Analisar(aluguel, SeisMeses);

        Assert.Equal(Natureza.Fixo, perfil.Natureza(T("Aluguel", Direcao.Saida, 1010, "moradia", 12)));
        Assert.Equal(Natureza.ForaDoPadrao, perfil.Natureza(T("Aluguel", Direcao.Saida, 3000, "moradia", 12)));
        Assert.Equal(Natureza.Variavel, perfil.Natureza(T("Cinema", Direcao.Saida, 40, "lazer", 12)));
        Assert.Equal(Natureza.RendaExtra, perfil.Natureza(T("13º salário", Direcao.Entrada, 2000, CatalogoCategorias.DecimoTerceiro, 12)));
        Assert.Null(perfil.Natureza(T("Aplicação RDB", Direcao.Saida, 500, CatalogoCategorias.Investimentos, 12)));
        Assert.Equal(10, perfil.FixoDe(aluguel[0])!.DiaTipico);
    }
}
