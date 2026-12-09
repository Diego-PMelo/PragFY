using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Tests;

public class NormalizacaoDescricaoTests
{
    [Theory]
    [InlineData("PIX RECEBIDO J SILVA 21/11", "pix recebido j silva")]
    [InlineData("Pix recebido J Silva 05/12", "pix recebido j silva")]
    [InlineData("COMPRA DEB 2211 LOJA 04", "compra deb loja")]
    [InlineData("PAG*MP 8812 SÃO PAULO", "pag*mp sao paulo")]
    [InlineData("  Farmácia   Popular  ", "farmacia popular")]
    public void Chave_ignora_numeros_acentos_e_caixa(string descricao, string esperado)
    {
        Assert.Equal(esperado, NormalizacaoDescricao.Chave(descricao));
    }
}

public class CategorizacaoTests
{
    [Theory]
    [InlineData("Salary", Direcao.Entrada, "salario")]
    [InlineData("Groceries", Direcao.Saida, "mercado")]
    [InlineData("Gas stations", Direcao.Saida, "transporte")]
    [InlineData("Food delivery", Direcao.Saida, "delivery-app")]
    [InlineData("Gambling", Direcao.Saida, "apostas")]
    [InlineData("Bank fees", Direcao.Saida, "tarifas")]
    [InlineData("Interests charged", Direcao.Saida, "juros")]
    [InlineData("Credit card payment", Direcao.Saida, CatalogoCategorias.FaturaCartao)]
    [InlineData("Transfers - same ownership", Direcao.Entrada, CatalogoCategorias.EntreContas)]
    [InlineData("Same person transfer", Direcao.Entrada, CatalogoCategorias.EntreContas)]
    [InlineData("Transfer - Internal", Direcao.Entrada, CatalogoCategorias.EntreContas)]
    [InlineData("Investments", Direcao.Saida, CatalogoCategorias.Investimentos)]     // plural
    [InlineData("Tax on financial operations", Direcao.Saida, "tarifas")]
    [InlineData("Healthcare", Direcao.Saida, "saude")]
    [InlineData("Airport and airlines", Direcao.Saida, "lazer")]
    [InlineData("Accomodation", Direcao.Saida, "lazer")]
    [InlineData("Cinema, theater and concerts", Direcao.Saida, "lazer")]
    [InlineData("Cashback", Direcao.Entrada, "outrasrec")]
    public void Mapeia_categorias_inequivocas_da_pluggy(string categoria, Direcao direcao, string esperado)
    {
        Assert.Equal(esperado, MapeamentoCategoriaAgregador.Mapear(categoria, direcao));
    }

    [Theory]
    [InlineData("Transfers", Direcao.Entrada)]       // Pix de terceiros: pode ser bico, venda, presente...
    [InlineData("Shopping", Direcao.Saida)]          // genérico demais
    [InlineData("Salary", Direcao.Saida)]            // sentido não combina
    [InlineData(null, Direcao.Saida)]
    public void O_que_e_ambiguo_fica_pendente(string? categoria, Direcao direcao)
    {
        Assert.Null(MapeamentoCategoriaAgregador.Mapear(categoria, direcao));
    }

    // Descrições reais (Nubank e Caixa) que a categoria da Pluggy não resolvia
    [Theory]
    [InlineData("Pagamento de fatura", Direcao.Saida, "Transfers", CatalogoCategorias.FaturaCartao)]
    [InlineData("Pagamento efetuado CARTOES CAIXA ELO PF", Direcao.Saida, "Transfers", CatalogoCategorias.FaturaCartao)]
    [InlineData("Aplicação RDB", Direcao.Saida, "Investments", CatalogoCategorias.Investimentos)]
    [InlineData("Resgate RDB", Direcao.Entrada, "Investments", CatalogoCategorias.Investimentos)]
    [InlineData("Valor adicionado na conta por cartão de crédito", Direcao.Entrada, "Transfer - Internal", CatalogoCategorias.EntreContas)]
    [InlineData("IOF de compra internacional", Direcao.Saida, "Tax on financial operations", "tarifas")]
    [InlineData("Reembolso recebido pelo Pix - UBER DO BRASIL TECNOLOGIA LTDA", Direcao.Entrada, "Taxi and ride-hailing", "outrasrec")]
    [InlineData("Transferência recebida - SECR DA RECEITA FEDERAL LOTE 0123", Direcao.Entrada, "Transfers", "outrasrec")]
    [InlineData("Compra no débito - BAR DA ESQUINA", Direcao.Saida, "Shopping", "delivery")]
    [InlineData("Compra no débito - BURGER KING", Direcao.Saida, "Shopping", "delivery")]
    [InlineData("Compra no débito - FARMACIAS EXEMPLO", Direcao.Saida, "Shopping", "saude")]
    [InlineData("Compra no débito - CENTRO OTICO MODELO", Direcao.Saida, "Shopping", "saude")]
    [InlineData("Transferência enviada pelo Pix - IFOOD PAGO INSTITUICAO DE PAGAMENTO S A", Direcao.Saida, "Services", CatalogoCategorias.PixSaida)]   // o banco do iFood, não o app
    [InlineData("Transferência enviada pelo Pix - NUUVEM LTDA", Direcao.Saida, "Services", CatalogoCategorias.AppsEJogos)]
    [InlineData("LATAM AIR*FMYZJS", Direcao.Saida, "Airport and airlines", "lazer")]
    [InlineData("EBN*CRUNCHYRO", Direcao.Saida, "Services", "streaming")]
    [InlineData("EC *MELIMAIS", Direcao.Saida, "Online shopping", "streaming")]
    [InlineData("MERCADOLIVRE*MERCADOL", Direcao.Saida, "Shopping", "compras-online")]
    [InlineData("MERCADO*MERCADOLIVRE", Direcao.Saida, "Shopping", "compras-online")]          // não é supermercado
    [InlineData("PG *CATARSE CRIS ORDE", Direcao.Saida, "Shopping", "outros")]
    [InlineData("Pagamento efetuado PAGSEGURO TECNOLOGIA LTDA", Direcao.Saida, "Services", "outros")]   // compra genérica
    [InlineData("Pagamento efetuado LOJAS FICTICIAS S A", Direcao.Saida, "Houseware", "outros")]
    [InlineData("Crédito de Amazon Music", Direcao.Entrada, "Online shopping", "outrasrec")]
    [InlineData("Parcela Paga | Emprestimo 10 Mil", Direcao.Saida, "Loans and financing", "parcelas")]
    [InlineData("Crédito em conta", Direcao.Entrada, "Loans and financing", CatalogoCategorias.EmprestimoRecebido)]   // o dinheiro do empréstimo
    [InlineData("Liberação de empréstimo pessoal", Direcao.Entrada, "Transfers", CatalogoCategorias.EmprestimoRecebido)]
    [InlineData("Saque Aniversário FGTS", Direcao.Entrada, "Transfers", CatalogoCategorias.Fgts)]                     // renda extra
    [InlineData("13º Salário 1ª parcela", Direcao.Entrada, "Salary", CatalogoCategorias.DecimoTerceiro)]
    [InlineData("Gratificação natalina", Direcao.Entrada, "Salary", CatalogoCategorias.DecimoTerceiro)]
    [InlineData("Pagamento de férias", Direcao.Entrada, "Salary", CatalogoCategorias.Ferias)]
    [InlineData("Salário mensal", Direcao.Entrada, "Salary", "salario")]
    public void Classifica_pela_descricao_o_que_o_agregador_nao_resolve(string descricao, Direcao direcao, string categoriaAgregador, string esperado)
    {
        var t = Transacao(descricao, direcao, categoriaAgregador);
        Assert.Equal((esperado, OrigemCategoria.Agregador), Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()));
    }

    // O pagamento da fatura como cada banco escreve, mesmo sem a categoria do agregador
    [Theory]
    [InlineData("PAGTO CARTAO CREDITO")]                    // Bradesco, Santander
    [InlineData("PAGTO. CARTÃO DE CRÉDITO 1234")]
    [InlineData("PAGAMENTO CARTAO CREDITO VISA")]
    [InlineData("PGTO CARTAO DE CREDITO OUROCARD")]         // BB
    [InlineData("PAG FAT CARTAO 0123")]                     // Caixa
    [InlineData("PG FATURA CARTAO")]
    [InlineData("Pagamento fatura Inter")]
    [InlineData("PAGAMENTO FATURA C6")]
    [InlineData("Pagamento da fatura")]
    [InlineData("DEB AUTOM FATURA CARTAO")]                 // débito automático
    [InlineData("DEB AUT CARTAO CREDITO")]
    [InlineData("Débito automático - Fatura do cartão")]
    [InlineData("Pagamento de boleto - FATURA CARTAO BANCO EXEMPLO")]
    public void Reconhece_o_pagamento_da_fatura_de_outros_bancos(string descricao)
    {
        var t = Transacao(descricao, Direcao.Saida, null);
        Assert.Equal((CatalogoCategorias.FaturaCartao, OrigemCategoria.Agregador), Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()));
    }

    // "Cartão" sozinho não é a fatura: compra no débito, anuidade e loja com "fat" no nome ficam onde estavam
    [Theory]
    [InlineData("PAGTO CARTAO DEBITO LOJA EXEMPLO", "Shopping", "outros")]
    [InlineData("COMPRA CARTAO DEB SUPERMERCADO EXEMPLO", "Shopping", "mercado")]
    [InlineData("ANUIDADE CARTAO CREDITO", "Bank fees", "tarifas")]
    [InlineData("PG *FATIMA LANCHES", "Shopping", "delivery")]
    public void Cartao_sem_fatura_nao_vira_pagamento_da_fatura(string descricao, string categoriaAgregador, string esperado)
    {
        var t = Transacao(descricao, Direcao.Saida, categoriaAgregador);
        Assert.Equal(esperado, Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()).CategoriaId);
    }

    // No cartão, o crédito do pagamento entra como "Pagamento recebido" e afins: não é estorno, não diminui a fatura
    [Theory]
    [InlineData("Pagamento recebido", true, CatalogoCategorias.FaturaCartao)]
    [InlineData("PAGAMENTO EFETUADO", true, CatalogoCategorias.FaturaCartao)]
    [InlineData("PGTO DEBITO CONTA", true, CatalogoCategorias.FaturaCartao)]
    [InlineData("Estorno de compra", true, "outrasrec")]
    [InlineData("Pagamento recebido", false, null)]          // na conta corrente, "pagamento recebido" pode ser de qualquer um
    public void Credito_de_pagamento_no_cartao_e_a_fatura(string descricao, bool noCartao, string? esperado)
    {
        var t = Transacao(descricao, Direcao.Entrada, null, noCartao: noCartao);
        Assert.Equal(esperado, Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()).CategoriaId);
    }

    // Todo Pix e toda TED vão para Transações, de pessoa ou de empresa, nos dois sentidos; só o Pix para um serviço online conhecido vai para Serviços
    [Theory]
    [InlineData("Transferência enviada pelo Pix|Clara Ribeiro Nunes", Direcao.Saida, "Transfers", CatalogoCategorias.PixSaida)]
    [InlineData("Transferência enviada pelo Pix - CLARA RIBEIRO NUNES", Direcao.Saida, "Transfers", CatalogoCategorias.PixSaida)]
    [InlineData("Transferência enviada pelo Pix|UBER DO BRASIL TECNOLOGIA LTDA", Direcao.Saida, "Taxi and ride-hailing", CatalogoCategorias.TransporteApp)]
    [InlineData("Transferência enviada pelo Pix|IFOOD.COM AGENCIA DE RESTAURANTES ONLINE S.A.", Direcao.Saida, "Food delivery", CatalogoCategorias.DeliveryApp)]
    [InlineData("Transferência enviada pelo Pix|CLARO S A", Direcao.Saida, "Telecommunications", CatalogoCategorias.PixSaida)]
    [InlineData("Pagamento de Pix", Direcao.Saida, "Transfer - PIX", CatalogoCategorias.PixSaida)]
    [InlineData("Transferência Recebida|JOSE CARLOS DE ALMEIDA", Direcao.Entrada, "Transfers", CatalogoCategorias.PixEntrada)]   // sem dizer o meio: Pix
    [InlineData("Transferência Recebida|12 345 678 JOSE CARLOS DE ALMEIDA", Direcao.Entrada, "Transfers", CatalogoCategorias.PixEntrada)]   // MEI
    [InlineData("PIX RECEBIDO MARIA A SOUZA 21/11", Direcao.Entrada, null, CatalogoCategorias.PixEntrada)]
    [InlineData("PIX ENVIADO JOAO DA SILVA", Direcao.Saida, "Transfer - PIX", CatalogoCategorias.PixSaida)]
    [InlineData("TED ENVIADA JOAO DA SILVA", Direcao.Saida, "Transfers", CatalogoCategorias.TedSaida)]
    [InlineData("TED RECEBIDA EMPRESA EXEMPLO LTDA", Direcao.Entrada, "Transfers", CatalogoCategorias.TedEntrada)]
    public void Pix_e_TED_vao_para_transacoes(string descricao, Direcao direcao, string? categoriaAgregador, string esperado)
    {
        var t = Transacao(descricao, direcao, categoriaAgregador);
        Assert.Equal((esperado, OrigemCategoria.Agregador), Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()));
    }

    // Empresa no Pix não é pessoa: vai para a categoria da empresa ou para "Outros gastos"
    [Theory]
    [InlineData("Transferência enviada pelo Pix|PAGBRASIL INSTITUICAO DE PAGAMENTO LTDA")]
    [InlineData("Transferência enviada pelo Pix|DLOCAL BRASIL INSTITUICAO DE PAGAMENTO S A")]
    [InlineData("Transferência enviada pelo Pix|LOJAS FICTICIAS SA COMERCIO E INDUSTRIA")]
    [InlineData("Transferência enviada pelo Pix|PIX Marketplace")]
    [InlineData("Transferência enviada pelo Pix|OPERADOR NACIONAL DO REGISTRO CIVIL DE PESSOAS NATURAIS")]
    [InlineData("Transferência enviada|EXEMPLO NEGOCIOS DIGITAIS LTDA")]
    [InlineData("Compra no débito|ROSANA TEIXEIRA")]          // compra no débito é loja, mesmo com nome de gente
    [InlineData("Transferência Recebida|Fulano de Tal")]          // sentido trocado: "recebida" numa saída
    [InlineData("Transferência enviada pelo Pix|ANA")]            // um nome só não basta
    public void Empresa_e_compra_nao_viram_transferencia_entre_pessoas(string descricao)
    {
        Assert.Null(TransferenciaEntrePessoas.NomeDaPessoa(descricao, Direcao.Saida));
    }

    // Só o nome, sem o prefixo da operação: o meio já aparece na seção e no ícone
    [Theory]
    [InlineData("Transferência enviada pelo Pix|PEDRO HENRIQUE DA COSTA", Direcao.Saida, "Pedro Henrique da Costa")]
    [InlineData("Transferência enviada pelo Pix|Pedro Henrique Da Costa", Direcao.Saida, "Pedro Henrique da Costa")]
    [InlineData("Transferência enviada pelo Pix|Maria Luísa Fontes", Direcao.Saida, "Maria Luísa Fontes")]
    [InlineData("Transferência Recebida|12345678 JOSE CARLOS DE ALMEIDA", Direcao.Entrada, "Jose Carlos de Almeida")]
    [InlineData("Compra no débito|BAR DO EXEMPLO", Direcao.Saida, "BAR DO EXEMPLO")]
    [InlineData("Compra no débito via NuPay|iFood", Direcao.Saida, "iFood")]
    [InlineData("Compra no débito - PIZZARIA DO BAIRRO", Direcao.Saida, "PIZZARIA DO BAIRRO")]
    [InlineData("COMPRA CARTAO DEBITO MERCADO EXEMPLO", Direcao.Saida, "MERCADO EXEMPLO")]
    [InlineData("Compra no crédito|LOJA FICTICIA", Direcao.Saida, "LOJA FICTICIA")]
    [InlineData("Pagamento efetuado|COMPANHIA DE LUZ EXEMPLO", Direcao.Saida, "COMPANHIA DE LUZ EXEMPLO")]
    [InlineData("Parcela Paga | Empréstimo pessoal", Direcao.Saida, "Empréstimo pessoal")]
    [InlineData("Reembolso recebido pelo Pix|UBER DO BRASIL TECNOLOGIA LTDA", Direcao.Entrada, "UBER DO BRASIL TECNOLOGIA LTDA")]
    [InlineData("Transferência enviada pelo Pix - CLARA RIBEIRO NUNES - •••.123.456-•• - BANCO EXEMPLO", Direcao.Saida, "Clara Ribeiro Nunes")]
    [InlineData("Aplicação RDB", Direcao.Saida, "Aplicação RDB")]                 // sem prefixo: fica como veio
    [InlineData("Pagamento de fatura", Direcao.Saida, "Pagamento de fatura")]
    [InlineData("Compra no débito", Direcao.Saida, "Compra no débito")]           // sem nome depois: não some tudo
    [InlineData("LOJA EXEMPLO - FILIAL CENTRO", Direcao.Saida, "LOJA EXEMPLO - FILIAL CENTRO")]   // " - " sem prefixo conhecido fica
    public void Descricao_para_exibir_mostra_so_o_nome(string descricao, Direcao direcao, string esperado)
    {
        Assert.Equal(esperado, Transacao(descricao, direcao, null).DescricaoParaExibir);
    }

    [Fact]
    public void O_meio_que_o_banco_informa_vale_mais_que_a_descricao()
    {
        var conexao = Conexao.Criar("u1", new ItemExterno("item", "Banco", null, "UPDATED", null, null, null), Conexao.OrigemMeuPluggy, DateTimeOffset.UtcNow);
        var conta = Conta.Criar(conexao, new ContaExterna("c1", TipoConta.Corrente, "Conta", null, 0, null, null, null), DateTimeOffset.UtcNow);
        var t = Domain.OpenFinance.Transacao.Criar(conta,
            new TransacaoExterna("t1", new DateOnly(2026, 11, 20), "Transferência Recebida|ACME", null, 900, Direcao.Entrada, "Transfers", null, true,
                MeioDePagamento: TransferenciaEntrePessoas.Ted, Contraparte: "Acme Servicos Ltda"),
            DateTimeOffset.UtcNow);

        Assert.Equal(CatalogoCategorias.TedEntrada, Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()).CategoriaId);
        Assert.Equal("Acme Servicos Ltda", t.ContraparteParaExibir);
    }

    [Fact]
    public void Pix_para_a_propria_conta_continua_entre_contas_e_reembolso_continua_reembolso()
    {
        Assert.Equal(CatalogoCategorias.EntreContas,
            Categorizador.Categorizar(Transacao("Transferência enviada pelo Pix|Fulano de Tal", Direcao.Saida, "Same person transfer"), new Dictionary<(string, Direcao), string>()).CategoriaId);
        Assert.Equal("outrasrec",
            Categorizador.Categorizar(Transacao("Reembolso recebido pelo Pix|UBER DO BRASIL", Direcao.Entrada, "Taxi and ride-hailing"), new Dictionary<(string, Direcao), string>()).CategoriaId);
    }

    [Fact]
    public void Entrada_de_outra_conta_sua_so_fica_entre_contas_com_a_saida_em_outra_conta_conectada()
    {
        var regras = new Dictionary<(string, Direcao), string>();
        var salario = Transacao("Transferência Recebida|Fulano de Tal", Direcao.Entrada, "Same person transfer", 4449.32m, data: new DateOnly(2026, 12, 1));
        SaidaEntreContas Saida(decimal valor, DateOnly data, Guid? conta = null) =>
            new(conta ?? Guid.NewGuid(), data, valor);

        // Sem o par, o dinheiro veio de fora do PragFy (o salário repassado de outro banco) e conta como entrada, pelo meio
        Assert.Equal(CatalogoCategorias.PixEntrada, Categorizador.Categorizar(salario, regras).CategoriaId);
        Assert.Equal(CatalogoCategorias.PixEntrada,
            Categorizador.Categorizar(salario, regras, saidasEntreContas: [Saida(4449.32m, new DateOnly(2026, 12, 1), salario.ContaId)]).CategoriaId);
        Assert.Equal(CatalogoCategorias.PixEntrada,
            Categorizador.Categorizar(salario, regras, saidasEntreContas: [Saida(4449.33m, new DateOnly(2026, 12, 1))]).CategoriaId);
        Assert.Equal(CatalogoCategorias.PixEntrada,
            Categorizador.Categorizar(salario, regras, saidasEntreContas: [Saida(4449.32m, new DateOnly(2026, 11, 27))]).CategoriaId);

        // Com a saída em outra conta conectada, o dinheiro só mudou de lugar
        Assert.Equal(CatalogoCategorias.EntreContas,
            Categorizador.Categorizar(salario, regras, saidasEntreContas: [Saida(4449.32m, new DateOnly(2026, 11, 28))]).CategoriaId);

        // O Pix no crédito continua entre contas: o par dele é a compra no cartão
        Assert.Equal(CatalogoCategorias.EntreContas, Categorizador.Categorizar(
            Transacao("Valor adicionado na conta por cartão de crédito", Direcao.Entrada, "Transfer - Internal"), regras).CategoriaId);
    }

    [Theory]
    [InlineData("Transferência enviada pelo Pix|64 385 096 FULANO DE TAL", Direcao.Saida, "Fulano de Tal")]
    [InlineData("Transferência Recebida|Fulano de Tal", Direcao.Entrada, "Fulano de Tal")]
    [InlineData("Transferência enviada pelo Pix|UBER DO BRASIL TECNOLOGIA LTDA", Direcao.Saida, "Uber do Brasil Tecnologia Ltda")]
    [InlineData("PIX ENVIADO JOAO DA SILVA", Direcao.Saida, "Joao da Silva")]
    public void A_contraparte_junta_as_variacoes_do_nome_e_aceita_empresa(string descricao, Direcao direcao, string esperado)
    {
        var t = Transacao(descricao, direcao, null);
        Assert.Equal(esperado, t.ContraparteParaExibir);
        Assert.Equal(NormalizacaoDescricao.Chave(esperado), t.ChaveContraparte);
        Assert.Null(Transacao("Pagamento de Pix", Direcao.Saida, null).ContraparteParaExibir);
    }

    [Fact]
    public void O_credito_que_bate_com_o_contrato_e_o_dinheiro_do_emprestimo()
    {
        var contrato = new ContratoDeEmprestimo(new DateOnly(2026, 6, 23), 30000);
        var regras = new Dictionary<(string, Direcao), string>();
        Assert.Equal(CatalogoCategorias.EmprestimoRecebido,
            Categorizador.Categorizar(Transacao("Crédito em conta", Direcao.Entrada, "Transfer - PIX", 29550, data: new DateOnly(2026, 6, 23)), regras, [contrato]).CategoriaId);
        // Outro dia ou outro valor: não é
        Assert.Null(Categorizador.Categorizar(Transacao("Crédito em conta", Direcao.Entrada, "Transfer - PIX", 29550, data: new DateOnly(2026, 7, 10)), regras, [contrato]).CategoriaId);
        Assert.Null(Categorizador.Categorizar(Transacao("Crédito em conta", Direcao.Entrada, "Transfer - PIX", 5000, data: new DateOnly(2026, 6, 23)), regras, [contrato]).CategoriaId);
    }

    [Fact]
    public void Regra_do_usuario_vence_a_transferencia_entre_pessoas()
    {
        // O Pix para a mesma pessoa todo mês pode ser o aluguel: o usuário ensina uma vez e vale para as próximas
        var t = Transacao("Transferência enviada pelo Pix|Clara Ribeiro Nunes", Direcao.Saida, "Transfers");
        var regras = new Dictionary<(string, Direcao), string> { [(t.ChaveDescricao, Direcao.Saida)] = "moradia" };
        Assert.Equal(("moradia", OrigemCategoria.Regra), Categorizador.Categorizar(t, regras));
    }

    // Sem dizer o que é: só o usuário sabe o que foi
    [Theory]
    [InlineData("Crédito em conta", Direcao.Entrada, "Transfer - PIX")]
    [InlineData("RPGTOKENIA", Direcao.Entrada, "Services")]       // entrada de serviço pode ser bico
    public void Transferencia_sem_nome_continua_pendente(string descricao, Direcao direcao, string categoriaAgregador)
    {
        var t = Transacao(descricao, direcao, categoriaAgregador);
        Assert.Equal((null, null), Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()));
    }

    [Fact]
    public void Termos_so_casam_inteiros()
    {
        // "bar" não casa com "barateiro"; "posto" não casa com "composto"
        Assert.Null(RegrasDescricao.Estabelecimento("transferencia enviada barateiro composto", Direcao.Saida));
        Assert.Null(RegrasDescricao.Estabelecimento("compra no debito bar da esquina", Direcao.Entrada));   // estabelecimento só vale para gasto
    }

    [Fact]
    public void Regra_do_usuario_vence_o_mapeamento_do_agregador()
    {
        var t = Transacao("PIX RECEBIDO J SILVA 21/11", Direcao.Entrada, "Salary");
        var regras = new Dictionary<(string, Direcao), string> { [("pix recebido j silva", Direcao.Entrada)] = "bicos" };

        Assert.Equal(("bicos", OrigemCategoria.Regra), Categorizador.Categorizar(t, regras));
        Assert.Equal(("salario", OrigemCategoria.Agregador), Categorizador.Categorizar(t, new Dictionary<(string, Direcao), string>()));
    }

    [Fact]
    public void Categoria_escolhida_pelo_usuario_nao_e_sobrescrita_pela_sincronizacao()
    {
        var t = Transacao("Mercado do bairro", Direcao.Saida, "Groceries");
        t.ClassificarPeloUsuario("outros");
        t.AplicarCategoriaAutomatica("mercado", OrigemCategoria.Agregador);

        Assert.Equal("outros", t.CategoriaId);
        Assert.Equal(OrigemCategoria.Usuario, t.OrigemCategoria);
    }

    [Theory]
    [InlineData("salario", Direcao.Entrada, true)]
    [InlineData("salario", Direcao.Saida, false)]
    [InlineData("mercado", Direcao.Saida, true)]
    [InlineData("mercado", Direcao.Entrada, false)]
    [InlineData(CatalogoCategorias.EntreContas, Direcao.Entrada, true)]
    [InlineData(CatalogoCategorias.EntreContas, Direcao.Saida, true)]
    [InlineData("nao-existe", Direcao.Saida, false)]
    public void Categoria_precisa_combinar_com_o_sentido(string categoria, Direcao direcao, bool combina)
    {
        Assert.Equal(combina, Categorizador.CategoriaCombina(categoria, direcao));
    }

    internal static Transacao Transacao(string descricao, Direcao direcao, string? categoriaAgregador, decimal valor = 100m, string? categoriaId = null, DateOnly? data = null, bool noCartao = false)
    {
        var conexao = Conexao.Criar("u1", new ItemExterno("item", "Banco", null, "UPDATED", null, null, null), Conexao.OrigemMeuPluggy, DateTimeOffset.UtcNow);
        var conta = Conta.Criar(conexao, new ContaExterna("c1", noCartao ? TipoConta.Cartao : TipoConta.Corrente, "Conta", null, 0, null, null, null), DateTimeOffset.UtcNow);
        var t = Domain.OpenFinance.Transacao.Criar(conta,
            new TransacaoExterna(Guid.NewGuid().ToString(), data ?? new DateOnly(2026, 11, 20), descricao, null, valor, direcao, categoriaAgregador, null, true),
            DateTimeOffset.UtcNow);
        if (categoriaId is not null) t.ClassificarPeloUsuario(categoriaId);
        return t;
    }
}

public class IdentificacaoDividasTests
{
    [Fact]
    public void Emprestimo_com_saldo_vira_divida_e_quitado_nao()
    {
        var dividas = IdentificacaoDividas.DeEmprestimos(
        [
            new("l1", "Crediário Geladeira", "FINANCING", 1080m, 0.035m, 6),
            new("l2", "Empréstimo antigo", "LOAN", 0m, 0.04m, 0),
            new("l3", "Sem saldo informado", "LOAN", null, null, null),
        ]).ToList();

        var d = Assert.Single(dividas);
        Assert.Equal(TipoDivida.Financiamento, d.Tipo);
        Assert.Equal(1080m, d.Saldo);
        Assert.Equal(0.035m, d.TaxaMensal);
    }

    [Fact]
    public void Cheque_especial_em_uso_vira_divida()
    {
        var conta = new ContaExterna("c1", TipoConta.Corrente, "Conta", null, -480m, null, 480m, null);
        Assert.Equal(480m, IdentificacaoDividas.DeChequeEspecial(conta)!.Saldo);
        Assert.Null(IdentificacaoDividas.DeChequeEspecial(conta with { ChequeEspecialUsado = 0 }));
    }

    [Fact]
    public void Cartao_so_vira_divida_quando_a_ultima_fatura_vencida_teve_encargos_de_atraso()
    {
        var hoje = new DateOnly(2026, 11, 25);
        var cartao = new ContaExterna("k1", TipoConta.Cartao, "Visa", "1234", 3200m, 5000m, null, 200m);
        FaturaExterna Fatura(int dia, decimal encargos) => new($"f{dia}", new DateOnly(2026, 11, dia), 3000m, 200m, encargos);

        Assert.NotNull(IdentificacaoDividas.DeCartao(cartao, [Fatura(10, 416m), Fatura(30, 0)], hoje));
        Assert.Null(IdentificacaoDividas.DeCartao(cartao, [Fatura(10, 0)], hoje));
        Assert.Null(IdentificacaoDividas.DeCartao(cartao with { Saldo = 0 }, [Fatura(10, 416m)], hoje));
    }

    [Fact]
    public void Taxa_anual_vira_mensal_equivalente()
    {
        // 3% ao mês compostos = 42,58% ao ano
        Assert.Equal(0.03m, decimal.Round(IdentificacaoDividas.AnualParaMensal(0.425761m), 4));
    }
}

public class ResumoMensalTests
{
    [Fact]
    public void Transferencias_e_o_cartao_ficam_fora_e_o_pagamento_da_fatura_conta()
    {
        var t = CategorizacaoTests.Transacao;
        var resumo = CalculoResumoMensal.Calcular(
        [
            t("Salário", Direcao.Entrada, null, 1850m, "salario", null, false),
            t("Pix J Silva", Direcao.Entrada, null, 150m, null, null, false),                          // pendente
            t("Mercado", Direcao.Saida, null, 260m, "mercado", null, false),
            t("Aposta", Direcao.Saida, null, 40m, "apostas", null, false),
            // A compra no cartão é dívida até a fatura ser paga: o que sai da conta é o pagamento
            t("IFD*IFOOD", Direcao.Saida, null, 70m, CatalogoCategorias.DeliveryApp, null, true),
            t("Estorno no cartão", Direcao.Entrada, null, 20m, "outrasrec", null, true),
            t("Pagamento recebido", Direcao.Entrada, null, 900m, CatalogoCategorias.FaturaCartao, null, true),
            t("Pagamento de fatura", Direcao.Saida, null, 900m, CatalogoCategorias.FaturaCartao, null, false),
            t("Resgate", Direcao.Entrada, null, 500m, CatalogoCategorias.Investimentos, null, false),
        ]);

        Assert.Equal(2000m, resumo.Entradas);
        Assert.Equal(1200m, resumo.Saidas);
        Assert.Equal(800m, resumo.Resultado);
        Assert.Equal(1, resumo.Pendentes);
        Assert.Equal([CatalogoCategorias.FaturaCartao, "mercado", "apostas"], resumo.SaidasPorCategoria.Select(c => c.CategoriaId));
        Assert.Equal(900m, resumo.Destinos.Single(d => d.Destino == Destino.Dividas).Total);
    }

    [Fact]
    public void Emprestimo_e_entrada_e_a_parcela_paga_e_saida()
    {
        var t = CategorizacaoTests.Transacao;
        var resumo = CalculoResumoMensal.Calcular(
        [
            t("Salário", Direcao.Entrada, null, 4000m, "salario"),
            t("Crédito em conta", Direcao.Entrada, null, 30000m, CatalogoCategorias.EmprestimoRecebido),
            t("Parcela Paga | Credito Pessoal", Direcao.Saida, null, 1076.12m, "parcelas"),
        ]);

        Assert.Equal(34000m, resumo.Entradas);
        Assert.Equal(1076.12m, resumo.Saidas);
    }

    [Fact]
    public void Guardado_e_o_que_foi_para_a_caixinha_menos_o_que_voltou()
    {
        var t = CategorizacaoTests.Transacao;
        var resumo = CalculoResumoMensal.Calcular(
        [
            t("Salário", Direcao.Entrada, null, 4449.32m, "salario"),
            t("Aplicação RDB", Direcao.Saida, null, 10000m, CatalogoCategorias.Investimentos),
            t("Resgate RDB", Direcao.Entrada, null, 1500m, CatalogoCategorias.Investimentos),
        ]);

        Assert.Equal(0m, resumo.Saidas);                // guardar não é gastar
        Assert.Equal(8500m, resumo.Guardado);
    }

    [Fact]
    public void Parcela_futura_so_conta_quando_chegar_o_dia()
    {
        var t = CategorizacaoTests.Transacao;
        var hoje = new DateOnly(2026, 12, 2);
        var transacoes = new[]
        {
            t("Mercado", Direcao.Saida, null, 260m, "mercado", new DateOnly(2026, 12, 1)),
            t("Mercadolivre*Mercadol 6/10", Direcao.Saida, null, 106.90m, "outros", new DateOnly(2026, 12, 16)),
            t("Caixinha", Direcao.Saida, null, 1000m, CatalogoCategorias.Investimentos, new DateOnly(2026, 12, 20)),   // transferência: fora de tudo
        };

        var resumo = CalculoResumoMensal.Calcular(transacoes, hoje);
        Assert.Equal(260m, resumo.Saidas);
        Assert.Equal(106.90m, resumo.SaidasPrevistas);
        Assert.Equal(["mercado"], resumo.SaidasPorCategoria.Select(c => c.CategoriaId));

        // No dia 16 ela passa a contar
        Assert.Equal(366.90m, CalculoResumoMensal.Calcular(transacoes, new DateOnly(2026, 12, 16)).Saidas);
    }
}

public class EvolucaoTests
{
    [Fact]
    public void Meses_fechados_a_partir_do_primeiro_com_transacoes()
    {
        var t = CategorizacaoTests.Transacao;
        DateOnly D(int mes, int dia) => new(2026, mes, dia);
        var meses = CalculoEvolucao.Calcular(
        [
            t("Salário", Direcao.Entrada, null, 4000m, "salario", D(9, 5)),
            t("Mercado", Direcao.Saida, null, 300m, "mercado", D(9, 10)),
            t("Salário", Direcao.Entrada, null, 4200m, "salario", D(11, 5)),
            t("Mercado", Direcao.Saida, null, 350m, "mercado", D(11, 8)),
            t("Pagamento de fatura", Direcao.Saida, null, 900m, CatalogoCategorias.FaturaCartao, D(11, 10)),
            t("Aplicação RDB", Direcao.Saida, null, 500m, CatalogoCategorias.Investimentos, D(11, 12)),
            // Compra no cartão é dívida até a fatura ser paga, e dezembro ainda não fechou
            t("Loja", Direcao.Saida, null, 120m, "roupas", D(11, 15), true),
            t("Salário", Direcao.Entrada, null, 4300m, "salario", D(12, 5)),
        ], inicio: D(8, 1), fim: D(12, 1), hoje: D(12, 4));

        // Agosto não aparece (o banco ainda não estava conectado); outubro, sem movimento, aparece zerado
        Assert.Equal(["2026-09", "2026-10", "2026-11"], meses.Select(m => m.Mes));
        Assert.Equal((4000m, 300m, 0m, 0m), (meses[0].Receitas, meses[0].Despesas, meses[0].Dividas, meses[0].Investido));
        Assert.Equal((0m, 0m), (meses[1].Receitas, meses[1].Despesas));
        Assert.Equal((4200m, 350m, 900m, 500m), (meses[2].Receitas, meses[2].Despesas, meses[2].Dividas, meses[2].Investido));
        Assert.Equal([CatalogoCategorias.FaturaCartao, "mercado"], meses[2].GastosPorCategoria.Select(c => c.CategoriaId));
        Assert.Equal("salario", Assert.Single(meses[2].ReceitasPorCategoria).CategoriaId);
    }

    [Fact]
    public void Sem_transacoes_nao_ha_meses()
    {
        Assert.Empty(CalculoEvolucao.Calcular([], new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4)));
    }
}
