using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using PragFy.Api.Categorias;
using PragFy.Api.Diagnosticos;
using PragFy.Api.Edicoes;
using PragFy.Api.Identidade;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Identidade;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Protecao;

var builder = WebApplication.CreateBuilder(args);

// Telemetria, health checks, service discovery e resiliência (projeto PragFy.ServiceDefaults)
builder.AddServiceDefaults();

// Edição e feature flags (ADR 0008)
builder.Services.Configure<OpcoesPragFy>(builder.Configuration.GetSection(OpcoesPragFy.Secao));
builder.Services.AddFeatureManagement();

// PostgreSQL: a string de conexão "pragfydb" vem do Aspire no desenvolvimento e do Key Vault em produção.
// Sem pool de DbContext: o contexto recebe o usuário da requisição para filtrar os dados por usuário.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, UsuarioAtual>();
builder.Services.AddDbContext<PragFyDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("pragfydb")));
builder.EnrichNpgsqlDbContext<PragFyDbContext>();

// Contas: ASP.NET Core Identity com tokens bearer (o app guarda o token no armazenamento seguro)
builder.Services.AddAuthorization();
builder.Services.AddIdentityApiEndpoints<Usuario>(o =>
    {
        o.User.RequireUniqueEmail = true;
        // Senha: vale o tamanho, não regras de composição (recomendação do NIST SP 800-63B)
        o.Password.RequiredLength = 10;
        o.Password.RequireUppercase = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireDigit = false;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<PragFyDbContext>();

// Chaves da criptografia no banco, para sobreviverem a reinícios (tokens e texto livre)
builder.Services.AddDataProtection()
    .SetApplicationName("PragFy")
    .PersistKeysToDbContext<PragFyDbContext>();
builder.Services.AddSingleton<ProtecaoDeTexto>();
builder.Services.AddSingleton(TimeProvider.System);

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
app.UseAuthentication();
app.UseValidacaoDoToken();   // conta apagada ou senha trocada derrubam os tokens antigos
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapConfig();
app.MapConta();
app.MapCategorias();
app.MapDiagnostico();

app.Run();
