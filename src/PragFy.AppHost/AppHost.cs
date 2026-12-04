// Sobe o ambiente de desenvolvimento do PragFy: PostgreSQL (em Docker) e a API.
// Rode com: dotnet run --project src/PragFy.AppHost
using System.Diagnostics;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

const string containerDoBanco = "pragfy-dev-postgres";

var builder = DistributedApplication.CreateBuilder(args);

// Um container só, com nome fixo: em vez de criar um novo (postgres-xxxx) a cada execução e deixar os antigos
// para trás quando o AppHost é fechado à força, o Aspire substitui o container com este nome.
// Os dados ficam no volume e sobrevivem entre execuções.
var postgres = builder.AddPostgres("postgres")
    .WithContainerName(containerDoBanco)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume("pragfy-postgres-data");

var db = postgres.AddDatabase("pragfydb");

builder.AddDotnetProject("api", "../PragFy.Api/PragFy.Api.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health");

var app = builder.Build();

// Container persistente continua rodando quando o AppHost para. Para não gastar memória nem deixar
// container sobrando, ele é apagado ao sair (os dados ficam no volume); na próxima execução o Aspire cria de novo.
app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(() =>
{
    try
    {
        using var docker = Process.Start(new ProcessStartInfo("docker", ["rm", "-f", containerDoBanco])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        });
        docker?.WaitForExit(TimeSpan.FromSeconds(20));
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"Não foi possível apagar o container {containerDoBanco}: {e.Message}");
    }
});

app.Run();
