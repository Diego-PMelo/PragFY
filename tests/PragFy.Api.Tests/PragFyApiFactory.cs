using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Domain.Push;
using Testcontainers.PostgreSql;

namespace PragFy.Api.Tests;

/// <summary>
/// Sobe a API de verdade contra um PostgreSQL real em Docker (Testcontainers).
/// As migrations são aplicadas na inicialização, como no desenvolvimento.
/// O Open Finance é substituído por <see cref="OpenFinanceFalso"/> e os jobs do Hangfire ficam desligados.
/// </summary>
public sealed class PragFyApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    internal OpenFinanceFalso OpenFinance { get; } = new();
    internal IAFalsa IA { get; } = new();
    internal PushFalso Push { get; } = new();

    public Task InitializeAsync() => _postgres.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:pragfydb", _postgres.GetConnectionString());
        builder.UseSetting("Jobs:Habilitados", "false");
        builder.ConfigureTestServices(s =>
        {
            s.RemoveAll<IOpenFinanceProvider>();
            s.AddSingleton<IOpenFinanceProvider>(OpenFinance);
            // Nenhum teste consulta o Banco Central de verdade
            s.RemoveAll<IJurosDeMercado>();
            s.AddSingleton<IJurosDeMercado>(new JurosFalsos());
            // Nem a Claude
            s.RemoveAll<IAssistenteIA>();
            s.RemoveAll<ILoteDeAnalises>();
            s.AddSingleton<IAssistenteIA>(IA);
            s.AddSingleton<ILoteDeAnalises>(IA);
            // Nem o Expo Push
            s.RemoveAll<IEnvioPush>();
            s.AddSingleton<IEnvioPush>(Push);
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
