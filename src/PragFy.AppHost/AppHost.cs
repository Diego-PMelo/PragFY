// Sobe o ambiente de desenvolvimento do PragFy: PostgreSQL (em Docker) e a API.
// Rode com: dotnet run --project src/PragFy.AppHost
var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("pragfy-postgres-data");   // os dados sobrevivem entre execuções

var db = postgres.AddDatabase("pragfydb");

builder.AddDotnetProject("api", "../PragFy.Api/PragFy.Api.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health");

builder.Build().Run();
