using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PragFy.Api.Identidade;
using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.IA;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.IA;

/// <summary>
/// Análise mensal em lote (Batch API, metade do preço): no dia 1 manda um pedido por usuário com diagnóstico;
/// de hora em hora confere se o lote terminou e guarda as análises, avisando cada usuário.
/// </summary>
public sealed class AnaliseMensalJob(IServiceScopeFactory escopos, ILogger<AnaliseMensalJob> log)
{
    public const string IdCriar = "analise-mensal-criar";
    public const string CronCriar = "0 8 1 * *";       // dia 1, 8h (Brasília)
    public const string IdColetar = "analise-mensal-coletar";
    public const string CronColetar = "15 * * * *";    // de hora em hora

    public async Task CriarLoteAsync(CancellationToken ct)
    {
        List<string> usuarios;
        string mes;
        await using (var escopo = escopos.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
            mes = escopo.ServiceProvider.GetRequiredService<ServicoIA>().MesAnterior();
            if (await db.LotesAnalises.AnyAsync(l => l.Mes == mes, ct))
                return;   // já mandado neste mês
            // Só quem respondeu o diagnóstico e não desligou a IA nas configurações
            usuarios = await db.Diagnosticos.IgnoreQueryFilters()
                .Where(d => db.Users.Any(u => u.Id == d.UsuarioId && u.IaAtivada))
                .Select(d => d.UsuarioId).ToListAsync(ct);
        }

        var pedidos = new List<(string, string)>();
        foreach (var usuarioId in usuarios)
        {
            await using var escopo = escopos.CreateAsyncScope();
            escopo.ServiceProvider.GetRequiredService<UsuarioAtual>().DefinirParaTarefa(usuarioId);
            if (await escopo.ServiceProvider.GetRequiredService<ServicoIA>().ContextoDaAnaliseAsync(mes, ct) is { } contexto)
                pedidos.Add((usuarioId, contexto));
        }
        if (pedidos.Count == 0) return;

        await using (var escopo = escopos.CreateAsyncScope())
        {
            var loteId = await escopo.ServiceProvider.GetRequiredService<ILoteDeAnalises>().CriarAsync(pedidos, ct);
            var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
            db.LotesAnalises.Add(LoteAnalises.Criar(loteId, mes, TimeProvider.System.GetUtcNow()));
            await db.SaveChangesAsync(ct);
            log.LogInformation("Lote de análises de {Mes} criado com {Pedidos} pedidos", mes, pedidos.Count);
        }
    }

    public async Task ColetarAsync(CancellationToken ct)
    {
        List<LoteAnalises> abertos;
        await using (var escopo = escopos.CreateAsyncScope())
            abertos = await escopo.ServiceProvider.GetRequiredService<PragFyDbContext>().LotesAnalises.Where(l => !l.Concluido).ToListAsync(ct);

        foreach (var lote in abertos)
        {
            IReadOnlyList<(string Id, RespostaIA<AnaliseProposta>? Resposta)>? resultados;
            await using (var escopo = escopos.CreateAsyncScope())
                resultados = await escopo.ServiceProvider.GetRequiredService<ILoteDeAnalises>().ObterResultadosAsync(lote.LoteIdExterno, ct);
            if (resultados is null) continue;   // ainda processando

            foreach (var (usuarioId, resposta) in resultados.Where(r => r.Resposta is not null))
            {
                await using var escopo = escopos.CreateAsyncScope();
                escopo.ServiceProvider.GetRequiredService<UsuarioAtual>().DefinirParaTarefa(usuarioId);
                var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
                var agora = TimeProvider.System.GetUtcNow();
                await escopo.ServiceProvider.GetRequiredService<ServicoIA>().SalvarAnaliseAsync(usuarioId, lote.Mes, resposta!.Valor, ct);
                db.UsosIA.Add(UsoIA.Registrar(usuarioId, "analise", resposta.Uso, agora, emLote: true));
                var nomeMes = DateTime.ParseExact(lote.Mes, "yyyy-MM", CultureInfo.InvariantCulture).ToString("MMMM", new CultureInfo("pt-BR"));
                db.Notificacoes.Add(Notificacao.Criar(usuarioId, "analise-mensal", $"Sua análise de {nomeMes} está pronta",
                    resposta.Valor.Titulo, "/analises", agora));
                await db.SaveChangesAsync(ct);
            }

            await using (var escopo = escopos.CreateAsyncScope())
            {
                var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
                (await db.LotesAnalises.SingleAsync(l => l.Id == lote.Id, ct)).Concluir(TimeProvider.System.GetUtcNow());
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
