using Hangfire;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Push;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Notificacoes;

/// <summary>
/// Leva para o celular os avisos novos do app ("A classificar", análise do mês, conexão com problema...).
/// Roda a cada minuto e não depende de quem criou o aviso: todo aviso novo vira push uma vez.
/// </summary>
public sealed class EnvioDePushJob(IServiceScopeFactory escopos, TimeProvider relogio, ILogger<EnvioDePushJob> log)
{
    public const string Id = "enviar-push";
    public const string Cron = "* * * * *";
    private const int LotePorExecucao = 200;

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    [AutomaticRetry(Attempts = 0)]   // quem falhou fica pendente e vai na próxima execução
    public async Task EnviarPendentesAsync(CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<PragFyDbContext>();
        var agora = relogio.GetUtcNow();

        var pendentes = await db.Notificacoes.IgnoreQueryFilters()
            .Where(n => n.PushEnviadoEm == null)
            .OrderBy(n => n.CriadaEm)
            .Take(LotePorExecucao)
            .ToListAsync(ct);
        if (pendentes.Count == 0) return;

        var usuarios = pendentes.Select(n => n.UsuarioId).Distinct().ToList();
        var dispositivos = await db.Dispositivos.IgnoreQueryFilters().Where(d => usuarios.Contains(d.UsuarioId)).ToListAsync(ct);

        var envios = new List<(MensagemPush Mensagem, Dispositivo Dispositivo)>();
        foreach (var n in pendentes)
        {
            // Aviso lido ou velho não vira push; sem celular registrado, fica só no app
            if (n.MerecePush(agora))
                envios.AddRange(dispositivos.Where(d => d.UsuarioId == n.UsuarioId)
                    .Select(d => (new MensagemPush(d.Token, n.Titulo, n.Texto, n.Link), d)));
            n.MarcarPushEnviado(agora);
        }

        if (envios.Count > 0)
        {
            IReadOnlyList<ResultadoPush> resultados;
            try
            {
                resultados = await escopo.ServiceProvider.GetRequiredService<IEnvioPush>().EnviarAsync(envios.Select(e => e.Mensagem).ToList(), ct);
            }
            catch (HttpRequestException e)
            {
                // Nada é marcado: a próxima execução tenta de novo (enquanto o aviso tiver menos de 24 horas)
                log.LogWarning(e, "Falha ao enviar {Quantidade} push; nova tentativa no próximo minuto", envios.Count);
                return;
            }

            var invalidos = envios.Zip(resultados).Where(x => x.Second == ResultadoPush.TokenInvalido).Select(x => x.First.Dispositivo).Distinct().ToList();
            db.Dispositivos.RemoveRange(invalidos);
            log.LogInformation("Push: {Enviados} enviados, {Invalidos} celulares removidos", resultados.Count(r => r == ResultadoPush.Enviado), invalidos.Count);
        }

        await db.SaveChangesAsync(ct);
    }
}
