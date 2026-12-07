using Hangfire;

namespace PragFy.Api.OpenFinance;

/// <summary>Pede a sincronização de uma conexão fora da requisição (webhook da Belvo, banco recém-conectado).</summary>
public interface IFilaDeSincronizacao
{
    Task EnfileirarAsync(string usuarioId, Guid conexaoId, CancellationToken ct);
}

/// <summary>Com os jobs ligados: o Hangfire roda a sincronização em segundo plano e tenta de novo se falhar.</summary>
public sealed class FilaDeSincronizacaoHangfire(IBackgroundJobClient jobs) : IFilaDeSincronizacao
{
    public Task EnfileirarAsync(string usuarioId, Guid conexaoId, CancellationToken ct)
    {
        jobs.Enqueue<SincronizacaoJob>(j => j.SincronizarConexaoAsync(usuarioId, conexaoId, CancellationToken.None));
        return Task.CompletedTask;
    }
}

/// <summary>Sem jobs (testes): sincroniza na hora. Falha fica registrada na conexão, como no job.</summary>
public sealed class FilaDeSincronizacaoImediata(SincronizacaoJob job, ILogger<FilaDeSincronizacaoImediata> log) : IFilaDeSincronizacao
{
    public async Task EnfileirarAsync(string usuarioId, Guid conexaoId, CancellationToken ct)
    {
        try
        {
            await job.SincronizarConexaoAsync(usuarioId, conexaoId, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "Falha ao sincronizar a conexão {ConexaoId}", conexaoId);
        }
    }
}
