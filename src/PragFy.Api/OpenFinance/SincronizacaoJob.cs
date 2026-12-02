using Microsoft.EntityFrameworkCore;
using PragFy.Api.Identidade;
using PragFy.Infrastructure.IA;
using PragFy.Infrastructure.OpenFinance;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.OpenFinance;

/// <summary>
/// Sincronização diária (Hangfire). O Meu Pluggy atualiza os bancos a cada 24 horas,
/// então uma passada por dia basta. Cada conexão roda com o usuário dono definido.
/// </summary>
public sealed class SincronizacaoJob(IServiceScopeFactory escopos, ILogger<SincronizacaoJob> log)
{
    public const string Id = "sincronizar-conexoes";

    /// <summary>Todo dia às 7h (Brasília).</summary>
    public const string Cron = "0 7 * * *";

    public async Task SincronizarTodasAsync(CancellationToken ct)
    {
        List<(Guid Id, string UsuarioId)> conexoes;
        await using (var escopo = escopos.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
            // Única consulta sem filtro por usuário: o job precisa ver as conexões de todos
            conexoes = (await db.Conexoes.IgnoreQueryFilters().Select(c => new { c.Id, c.UsuarioId }).ToListAsync(ct))
                .Select(c => (c.Id, c.UsuarioId)).ToList();
        }

        foreach (var (conexaoId, usuarioId) in conexoes)
        {
            try
            {
                await SincronizarConexaoAsync(usuarioId, conexaoId, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Uma conexão com problema não impede as outras; o erro fica registrado na conexão
                log.LogWarning(e, "Falha ao sincronizar a conexão {ConexaoId}", conexaoId);
            }
        }
    }

    public async Task<ResultadoSincronizacao> SincronizarConexaoAsync(string usuarioId, Guid conexaoId, CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<UsuarioAtual>().DefinirParaTarefa(usuarioId);
        var resultado = await escopo.ServiceProvider.GetRequiredService<SincronizadorOpenFinance>().SincronizarAsync(conexaoId, ct);

        // Com a IA ligada (chave no servidor e preferência do usuário), as pendentes novas já ganham uma sugestão de categoria
        var ia = escopo.ServiceProvider.GetRequiredService<ServicoIA>();
        if (resultado.Pendentes > 0 && await ia.LigadaAsync(ct))
        {
            try { await ia.SugerirCategoriasAsync(ct); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogWarning(e, "Não foi possível sugerir categorias depois de sincronizar a conexão {ConexaoId}", conexaoId);
            }
        }
        return resultado;
    }
}
