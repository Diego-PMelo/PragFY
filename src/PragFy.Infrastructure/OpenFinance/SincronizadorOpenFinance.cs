using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Infrastructure.OpenFinance;

public sealed record ResultadoSincronizacao(int Contas, int TransacoesNovas, int Pendentes, int Dividas);

/// <summary>
/// Traz os dados de uma conexão para o banco do PragFy: item, contas, transações (com categorização),
/// dívidas e notificações. Pode rodar quantas vezes quiser: o ID externo evita duplicar qualquer registro.
/// O DbContext precisa estar com o usuário dono da conexão definido.
/// </summary>
public sealed class SincronizadorOpenFinance(PragFyDbContext db, IOpenFinanceProvider openFinance, TimeProvider relogio)
{
    /// <summary>Na primeira sincronização, busca 12 meses de transações.</summary>
    public const int DiasPrimeiraCarga = 365;

    /// <summary>Nas seguintes, revisita os últimos dias (o banco ainda pode mudar transações recentes).</summary>
    public const int DiasDeRevisao = 10;

    /// <summary>
    /// Sobe quando o PragFy passa a guardar algo novo de cada transação: a conexão numa versão anterior busca de novo
    /// o período da primeira carga. 2: meio de pagamento (Pix ou TED) e quem está do outro lado.
    /// </summary>
    public const int VersaoDosDados = 2;

    public async Task<ResultadoSincronizacao> SincronizarAsync(Guid conexaoId, CancellationToken ct)
    {
        var conexao = await db.Conexoes.SingleAsync(c => c.Id == conexaoId, ct);
        try
        {
            return await SincronizarAsync(conexao, ct);
        }
        catch (Exception e) when (e is not OpenFinanceIndisponivelException and not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            var c = await db.Conexoes.SingleAsync(x => x.Id == conexaoId, ct);
            c.MarcarErro($"Falha ao sincronizar: {e.Message}");
            await db.SaveChangesAsync(ct);
            throw;
        }
    }

    private async Task<ResultadoSincronizacao> SincronizarAsync(Conexao conexao, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var hoje = DateOnly.FromDateTime(agora.UtcDateTime);

        var item = await openFinance.ObterItemAsync(conexao.ItemId, ct);
        if (item is null)
        {
            conexao.MarcarErro("O item não foi encontrado na Pluggy. Se você refez a autorização no Meu Pluggy, o itemId pode ter mudado.");
            Notificar(conexao.UsuarioId, Notificacao.TipoErroConexao, $"{conexao.Banco}: conexão não encontrada",
                "No app, em Bancos conectados, toque em \"Conectar meus bancos\" e autorize de novo no Meu Pluggy.", "/conexoes", agora);
            await db.SaveChangesAsync(ct);
            return new(0, 0, 0, 0);
        }
        conexao.AtualizarItem(item);

        // Contas
        var contasExternas = await openFinance.ListarContasAsync(conexao.ItemId, ct);
        var contas = await AtualizarDaConexaoAsync(db.Contas, conexao, contasExternas, e => e.Id,
            e => Conta.Criar(conexao, e, agora), removerSumidos: false, agora, ct);

        // Empréstimos antes das transações: o contrato (data e valor) reconhece o dinheiro dele entrando na conta
        var emprestimos = await openFinance.ListarEmprestimosAsync(conexao.ItemId, ct);
        var contratos = emprestimos.Where(e => e.DataContratacao is not null && e.ValorContratado is > 0)
            .Select(e => new ContratoDeEmprestimo(e.DataContratacao!.Value, e.ValorContratado!.Value))
            .Concat((await db.Dividas.Where(d => d.ConexaoId != conexao.Id && d.DataContratacao != null && d.ValorContratado != null)
                                     .Select(d => new { d.DataContratacao, d.ValorContratado }).ToListAsync(ct))
                    .Select(d => new ContratoDeEmprestimo(d.DataContratacao!.Value, d.ValorContratado!.Value)))
            .ToList();

        // Transações, já categorizadas
        var regras = await db.RegrasCategoria.ToDictionaryAsync(r => (r.ChaveDescricao, r.Direcao), r => r.CategoriaId, ct);
        var desde = conexao.SincronizadoEm is { } ultima && conexao.VersaoDosDados >= VersaoDosDados
            ? DateOnly.FromDateTime(ultima.UtcDateTime).AddDays(-DiasDeRevisao)
            : hoje.AddDays(-DiasPrimeiraCarga);

        // Saídas para outra conta da pessoa: a entrada "entre suas contas" sem uma delas em outra conta conectada conta como entrada
        var saidasEntreContas = (await db.Transacoes
                .Where(t => t.Direcao == Direcao.Saida && !t.NoCartao && t.CategoriaId == CatalogoCategorias.EntreContas).ToListAsync(ct))
            .Select(SaidaEntreContas.De).ToList();

        var novas = 0;
        var novasPendentes = 0;
        var faturasPorCartao = new Dictionary<string, IReadOnlyList<FaturaExterna>>();

        foreach (var externa in contasExternas)
        {
            var conta = contas[externa.Id];
            var transacoesExternas = await openFinance.ListarTransacoesAsync(externa.Id, desde, ct);
            var ids = transacoesExternas.Select(t => t.Id).ToList();
            var existentes = await db.Transacoes.Where(t => t.ContaId == conta.Id && ids.Contains(t.IdExterno))
                                                .ToDictionaryAsync(t => t.IdExterno, ct);

            foreach (var te in transacoesExternas)
            {
                var nova = !existentes.TryGetValue(te.Id, out var transacao);
                if (nova)
                {
                    transacao = Transacao.Criar(conta, te, agora);
                    db.Transacoes.Add(transacao);
                    existentes[te.Id] = transacao;
                    novas++;
                }
                else
                {
                    transacao!.Atualizar(te, agora);
                }

                var (categoria, origem) = Categorizador.Categorizar(transacao!, regras, contratos, saidasEntreContas);
                transacao!.AplicarCategoriaAutomatica(categoria, origem);
                if (transacao.Direcao == Direcao.Saida && !transacao.NoCartao && transacao.CategoriaId == CatalogoCategorias.EntreContas)
                    saidasEntreContas.Add(SaidaEntreContas.De(transacao));
                if (nova && transacao.Pendente)
                    novasPendentes++;
            }

            if (externa.Tipo == TipoConta.Cartao)
            {
                faturasPorCartao[externa.Id] = await openFinance.ListarFaturasAsync(externa.Id, ct);
                // Sem o fechamento do banco, estima pelas faturas fechadas: a fatura fecha uns dias antes de vencer
                var estimado = CicloDaFatura.EstimarPelasFaturas(faturasPorCartao[externa.Id], hoje);
                conta.EstimarCicloDaFatura(estimado?.Fechamento, estimado?.Vencimento);
            }
        }

        // O histórico fora da janela também acompanha as regras: as do PragFy melhoram a cada versão
        // e as do usuário crescem. Nunca mexe no que o usuário escolheu à mão.
        var historico = await db.Transacoes.Where(t => t.OrigemCategoria != OrigemCategoria.Usuario).ToListAsync(ct);
        foreach (var transacao in historico)
        {
            var (categoria, origem) = Categorizador.Categorizar(transacao, regras, contratos, saidasEntreContas);
            transacao.AplicarCategoriaAutomatica(categoria, origem);
        }

        // Dívidas: empréstimos, cheque especial em uso e cartão no rotativo
        var encontradas = IdentificacaoDividas.DeEmprestimos(emprestimos)
            .Concat(contasExternas.Select(IdentificacaoDividas.DeChequeEspecial).OfType<DividaEncontrada>())
            .Concat(contasExternas.Where(c => faturasPorCartao.ContainsKey(c.Id))
                                  .Select(c => IdentificacaoDividas.DeCartao(c, faturasPorCartao[c.Id], hoje))
                                  .OfType<DividaEncontrada>())
            .ToList();

        // Dívida que sumiu do banco foi quitada
        await AtualizarDaConexaoAsync(db.Dividas, conexao, encontradas, d => d.IdExterno,
            d => Divida.Criar(conexao, d, agora), removerSumidos: true, agora, ct);

        // Caixinhas e aplicações. Se o banco não liberar investimentos, a sincronização vale mesmo assim
        await SincronizarInvestimentosAsync(conexao, agora, ct);

        // Notificações
        if (novasPendentes > 0)
            Notificar(conexao.UsuarioId, Notificacao.TipoAClassificar,
                novasPendentes == 1 ? "1 transação para classificar" : $"{novasPendentes} transações para classificar",
                $"Chegaram movimentações do {conexao.Banco} que a gente não reconheceu. O que são elas?", "/classificar", agora);

        if (conexao.AutorizacaoVencendo(agora)
            && !await JaNotificadoAsync(Notificacao.TipoAutorizacaoVencendo, conexao.Banco, agora.AddDays(-7), ct))
            Notificar(conexao.UsuarioId, Notificacao.TipoAutorizacaoVencendo, $"{conexao.Banco}: autorização vencendo",
                $"A autorização do Meu Pluggy vence em {conexao.AutorizacaoExpiraEm:dd/MM/yyyy}. Em Bancos conectados, toque em \"Conectar meus bancos\" para renovar.",
                "/conexoes", agora);

        if (item.Status is "LOGIN_ERROR" or "OUTDATED"
            && !await JaNotificadoAsync(Notificacao.TipoErroConexao, conexao.Banco, agora.AddDays(-1), ct))
            Notificar(conexao.UsuarioId, Notificacao.TipoErroConexao, $"{conexao.Banco}: conexão com problema",
                "O banco parou de enviar os dados. Confira a conexão no Meu Pluggy.", "/conexoes", agora);

        conexao.MarcarSincronizada(agora);
        conexao.AtualizarVersaoDosDados(VersaoDosDados);
        await db.SaveChangesAsync(ct);

        var pendentesTotal = await db.Transacoes.CountAsync(t => t.CategoriaId == null, ct);
        return new(contasExternas.Count, novas, pendentesTotal, encontradas.Count);
    }

    private async Task SincronizarInvestimentosAsync(Conexao conexao, DateTimeOffset agora, CancellationToken ct)
    {
        IReadOnlyList<InvestimentoExterno> externos;
        try
        {
            externos = await openFinance.ListarInvestimentosAsync(conexao.ItemId, ct);
        }
        catch (Exception e) when (e is OpenFinanceIndisponivelException or HttpRequestException)
        {
            return;
        }

        // O resgatado por inteiro ou encerrado sai
        await AtualizarDaConexaoAsync(db.Investimentos, conexao, externos.Where(i => i.Ativo), e => e.Id,
            e => Investimento.Criar(conexao, e, agora), removerSumidos: true, agora, ct);
    }

    /// <summary>
    /// Atualiza pelo id externo o que já veio desta conexão e cria o que é novo. Com <paramref name="removerSumidos"/>,
    /// apaga o que o banco deixou de informar.
    /// </summary>
    private async Task<Dictionary<string, T>> AtualizarDaConexaoAsync<T, TExterno>(
        DbSet<T> tabela, Conexao conexao, IEnumerable<TExterno> externos, Func<TExterno, string> idExterno, Func<TExterno, T> criar,
        bool removerSumidos, DateTimeOffset agora, CancellationToken ct) where T : DadoDaConexao<TExterno>
    {
        var existentes = await tabela.Where(x => x.ConexaoId == conexao.Id).ToDictionaryAsync(x => x.IdExterno, ct);
        var vistos = new HashSet<string>();
        foreach (var externo in externos)
        {
            var id = idExterno(externo);
            vistos.Add(id);
            if (existentes.TryGetValue(id, out var existente)) existente.Atualizar(externo, agora);
            else tabela.Add(existentes[id] = criar(externo));
        }
        if (removerSumidos) tabela.RemoveRange(existentes.Values.Where(x => !vistos.Contains(x.IdExterno)));
        return existentes;
    }

    private Task<bool> JaNotificadoAsync(string tipo, string banco, DateTimeOffset desde, CancellationToken ct) =>
        db.Notificacoes.AnyAsync(n => n.Tipo == tipo && n.Titulo.StartsWith(banco) && n.CriadaEm >= desde, ct);

    private void Notificar(string usuarioId, string tipo, string titulo, string texto, string link, DateTimeOffset agora) =>
        db.Notificacoes.Add(Notificacao.Criar(usuarioId, tipo, titulo, texto, link, agora));
}
