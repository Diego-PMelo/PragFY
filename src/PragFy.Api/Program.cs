using System.Text.Json.Serialization;
using PragFy.Api.Categorias;
using PragFy.Infrastructure.Persistencia;

var builder = WebApplication.CreateBuilder(args);

// Telemetria, health checks, service discovery e resiliência (projeto PragFy.ServiceDefaults)
builder.AddServiceDefaults();

// PostgreSQL: a string de conexão "pragfydb" vem do Aspire no desenvolvimento e do Key Vault em produção
builder.AddNpgsqlDbContext<PragFyDbContext>("pragfydb");

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// O app web do Expo roda em outra origem (http://localhost:8081 no desenvolvimento)
var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origens).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await app.Services.AplicarMigrationsAsync();
}

app.UseCors();

app.MapDefaultEndpoints();
app.MapCategorias();

app.Run();
