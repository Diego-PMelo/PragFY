using System.Text.Json.Serialization;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using PragFy.Api.IA;
using PragFy.Api.Notificacoes;
using PragFy.Api.OpenFinance;
using PragFy.Domain.Push;
using PragFy.Infrastructure.Push;
using PragFy.Domain.IA;
using PragFy.Infrastructure.IA;
using PragFy.Api.Plano;
using PragFy.Domain.Plano;
using PragFy.Infrastructure.Bacen;
using PragFy.Infrastructure.Plano;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.OpenFinance;
using PragFy.Infrastructure.OpenFinance.Pluggy;
using PragFy.Infrastructure.OpenFinance.Belvo;
using PragFy.Domain.Edicoes;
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

// Edição e feature flags (docs/decisoes.md #1)
builder.Services.Configure<OpcoesPragFy>(builder.Configuration.GetSection(OpcoesPragFy.Secao));
builder.Services.AddFeatureManagement();

// PostgreSQL: a string de conexão "pragfydb" vem do Aspire no desenvolvimento e do .env do Docker Compose
// na edição Pessoal (deploy/pessoal, docs/decisoes.md #2).
// Sem pool de DbContext: o contexto recebe o usuário da requisição para filtrar os dados por usuário.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UsuarioAtual>();
builder.Services.AddScoped<IUsuarioAtual>(sp => sp.GetRequiredService<UsuarioAtual>());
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

// Segredos dos usuários (o Client Secret do Meu Pluggy), com a chave fora do banco (Segredos:Chave, CHAVE_SEGREDOS no .env)
builder.Services.Configure<OpcoesSegredos>(builder.Configuration.GetSection(OpcoesSegredos.Secao));
if (builder.Environment.IsDevelopment())
    builder.Services.PostConfigure<OpcoesSegredos>(o => { if (!o.Configurado) o.Chave = OpcoesSegredos.ChaveDeDesenvolvimento; });
builder.Services.AddSingleton<CofreDeSegredos>();
builder.Services.AddSingleton(TimeProvider.System);

// Open Finance: Meu Pluggy com as credenciais de cada conta (docs/decisoes.md #4 e #10). As do servidor
// (Pluggy:ClientId / Pluggy:ClientSecret) valem só para a conta do dono, enquanto ela não cadastra as próprias.
builder.Services.Configure<OpcoesPluggy>(builder.Configuration.GetSection(OpcoesPluggy.Secao));
builder.Services.AddSingleton<ChavesApiPluggy>();
builder.Services.AddScoped<IFonteDeCredenciaisPluggy, FonteDeCredenciaisPluggy>();
builder.Services.AddHttpClient<ClientePluggy>((sp, http) =>
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<OpcoesPluggy>>().Value.UrlBase));
builder.Services.AddScoped<MeuPluggyProvider>();

// Comercial: Belvo, com o widget dentro do app e webhooks (docs/decisoes.md #10a). Chaves em Belvo:SecretId / Belvo:SecretPassword
builder.Services.Configure<OpcoesBelvo>(builder.Configuration.GetSection(OpcoesBelvo.Secao));
builder.Services.AddHttpClient<ClienteBelvo>((sp, http) =>
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<OpcoesBelvo>>().Value.UrlBase));
builder.Services.AddScoped<BelvoProvider>();

// O agregador sai da edição em execução (docs/decisoes.md #9)
builder.Services.AddScoped<IOpenFinanceProvider>(sp =>
    sp.GetRequiredService<IOptions<OpcoesPragFy>>().Value.Edicao == Edicao.Comercial
        ? sp.GetRequiredService<BelvoProvider>()
        : sp.GetRequiredService<MeuPluggyProvider>());
builder.Services.AddScoped<SincronizadorOpenFinance>();
builder.Services.AddSingleton<SincronizacaoJob>();

// Juros de mercado (API Olinda do Banco Central, dados abertos) e o plano por fase
builder.Services.AddSingleton<CacheJurosBacen>();
builder.Services.AddHttpClient<IJurosDeMercado, JurosBacen>(http =>
{
    http.BaseAddress = new Uri("https://olinda.bcb.gov.br");
    http.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<ServicoPlano>();

// IA: Claude API (Anthropic:ApiKey no dotnet user-secrets / Key Vault)
builder.Services.Configure<OpcoesAnthropic>(builder.Configuration.GetSection(OpcoesAnthropic.Secao));
builder.Services.AddSingleton<ClienteAnthropic>();
builder.Services.AddScoped<IAssistenteIA, AssistenteClaude>();
builder.Services.AddScoped<ILoteDeAnalises, LoteDeAnalisesClaude>();
builder.Services.AddScoped<ServicoIA>();
builder.Services.AddSingleton<AnaliseMensalJob>();

// Push no celular pelo serviço do Expo (gratuito; Push:TokenAcessoExpo só se a segurança reforçada estiver ligada)
builder.Services.Configure<OpcoesPush>(builder.Configuration.GetSection(OpcoesPush.Secao));
builder.Services.AddHttpClient<IEnvioPush, ExpoPush>(http =>
{
    http.BaseAddress = new Uri(ExpoPush.UrlBase);
    http.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddSingleton<EnvioDePushJob>();

// Sincronização diária com Hangfire (desligável por configuração, como nos testes)
var jobsHabilitados = builder.Configuration.GetValue("Jobs:Habilitados", true);
if (jobsHabilitados)
{
    builder.Services.AddHangfire(h => h
        .UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(builder.Configuration.GetConnectionString("pragfydb"))));
    builder.Services.AddHangfireServer();
    builder.Services.AddSingleton<IFilaDeSincronizacao, FilaDeSincronizacaoHangfire>();
}
else
{
    builder.Services.AddSingleton<IFilaDeSincronizacao, FilaDeSincronizacaoImediata>();
}

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// O app web do Expo roda em outra origem (http://localhost:8081 no desenvolvimento)
var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origens).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

// No desenvolvimento sempre; na edição Pessoal (uma instância só) o Compose liga Banco:AplicarMigrations
if (app.Environment.IsDevelopment() || app.Configuration.GetValue("Banco:AplicarMigrations", false))
    await app.Services.AplicarMigrationsAsync();

app.UseCors();
app.UseAuthentication();
app.UseValidacaoDoToken();   // conta apagada ou senha trocada derrubam os tokens antigos
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapConfig();
app.MapConta();
app.MapCategorias();
app.MapDiagnostico();
app.MapOpenFinance();
app.MapMeuPluggy();
app.MapBelvo();
app.MapNotificacoes();
app.MapDispositivos();
app.MapPlano();
app.MapIA();

if (jobsHabilitados)
{
    if (app.Environment.IsDevelopment())
        app.UseHangfireDashboard("/hangfire");   // só acessível da própria máquina

    var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
    var brasilia = new RecurringJobOptions { TimeZone = PragFy.Domain.Brasilia.Fuso };
    jobs.AddOrUpdate<SincronizacaoJob>(SincronizacaoJob.Id, j => j.SincronizarTodasAsync(CancellationToken.None), SincronizacaoJob.Cron, brasilia);
    jobs.AddOrUpdate<EnvioDePushJob>(EnvioDePushJob.Id, j => j.EnviarPendentesAsync(CancellationToken.None), EnvioDePushJob.Cron, brasilia);

    // Análise mensal só roda com a chave da IA configurada
    if (app.Services.GetRequiredService<IOptions<OpcoesAnthropic>>().Value.Configurado)
    {
        jobs.AddOrUpdate<AnaliseMensalJob>(AnaliseMensalJob.IdCriar, j => j.CriarLoteAsync(CancellationToken.None), AnaliseMensalJob.CronCriar, brasilia);
        jobs.AddOrUpdate<AnaliseMensalJob>(AnaliseMensalJob.IdColetar, j => j.ColetarAsync(CancellationToken.None), AnaliseMensalJob.CronColetar, brasilia);
    }
    else
    {
        jobs.RemoveIfExists(AnaliseMensalJob.IdCriar);
        jobs.RemoveIfExists(AnaliseMensalJob.IdColetar);
    }
}

app.Run();
