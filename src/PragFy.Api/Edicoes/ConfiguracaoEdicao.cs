using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using PragFy.Domain.Edicoes;
using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;
using PragFy.Infrastructure.Identidade;
using PragFy.Infrastructure.OpenFinance.Belvo;
using PragFy.Infrastructure.Persistencia;

namespace PragFy.Api.Edicoes;

/// <summary>Seção "PragFy" do appsettings.</summary>
public sealed class OpcoesPragFy
{
    public const string Secao = "PragFy";

    public Edicao Edicao { get; set; } = Edicao.Pessoal;

    /// <summary>
    /// Fora do desenvolvimento, a criação da primeira conta exige este token no header
    /// <c>X-Token-Configuracao</c> (o app tem um campo para ele). Fica no .env da máquina, nunca no Git.
    /// </summary>
    public string? TokenConfiguracaoInicial { get; set; }
}

/// <summary>Feature flags (seção "FeatureManagement"). Os valores padrão por edição estão no appsettings.</summary>
public static class Funcionalidades
{
    /// <summary>
    /// Qualquer pessoa que alcança o servidor pode criar conta. Ligado por padrão: na Pessoal, cada conta usa o próprio
    /// Meu Pluggy, e o servidor só é alcançável pelo Tailscale (docs/decisoes.md #4). Desligado, só a conta do dono pode ser criada.
    /// </summary>
    public const string CadastroAberto = "CadastroAberto";

    /// <summary>Bancos conectados pelo widget da Belvo dentro do app (Comercial). Desligado na Pessoal (Meu Pluggy).</summary>
    public const string ConexaoPorWidget = "ConexaoPorWidget";
}

public sealed record FuncionalidadesResposta(bool CadastroAberto, bool ConexaoPorWidget);

/// <summary>O que o app precisa saber para montar as telas da edição em execução.</summary>
/// <param name="PrecisaTokenConfiguracao">A criação da conta do dono pede o token de configuração inicial (fora do desenvolvimento).</param>
/// <param name="UrlPortalConsentimentos">Onde o usuário vê e revoga os consentimentos do Open Finance (Comercial; nulo na Pessoal).</param>
public sealed record ConfigResposta(Edicao Edicao, bool PrecisaCriarConta, bool PrecisaTokenConfiguracao, bool OpenFinanceConfigurado, bool IaConfigurada,
    FuncionalidadesResposta Funcionalidades, string? UrlPortalConsentimentos = null);

public static class ConfigEndpoints
{
    public static IEndpointRouteBuilder MapConfig(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/config", ObterAsync)
            .WithName("ObterConfig")
            .WithTags("Config")
            .WithSummary("Edição em execução e funcionalidades ligadas")
            .AllowAnonymous();
        return app;
    }

    private static async Task<ConfigResposta> ObterAsync(
        IOptions<OpcoesPragFy> opcoes, IOptions<OpcoesBelvo> belvo, IFeatureManager features, PragFyDbContext db, IOpenFinanceProvider openFinance,
        IAssistenteIA ia, IHostEnvironment ambiente, CancellationToken ct)
    {
        var cadastroAberto = await features.IsEnabledAsync(Funcionalidades.CadastroAberto);
        var existeUsuario = await db.Users.AnyAsync(ct);
        return new ConfigResposta(
            opcoes.Value.Edicao,
            PrecisaCriarConta: !existeUsuario,
            PrecisaTokenConfiguracao: !existeUsuario && !cadastroAberto && !ambiente.IsDevelopment(),
            OpenFinanceConfigurado: await openFinance.ConfiguradoAsync(ct),
            IaConfigurada: ia.Configurado,
            new FuncionalidadesResposta(cadastroAberto, await features.IsEnabledAsync(Funcionalidades.ConexaoPorWidget)),
            opcoes.Value.Edicao == Edicao.Comercial ? belvo.Value.UrlPortalConsentimentos : null);
    }
}

/// <summary>Quem pode criar conta, conforme a edição (docs/decisoes.md #1).</summary>
public static class RegraDeCadastro
{
    public sealed record Decisao(bool Permitido, string? Motivo = null);

    /// <param name="cadastroAberto">Flag <see cref="Funcionalidades.CadastroAberto"/> (Comercial).</param>
    /// <param name="existeUsuario">Já há alguma conta no banco.</param>
    /// <param name="desenvolvimento">Ambiente de desenvolvimento (máquina local ou testes).</param>
    public static Decisao Decidir(bool cadastroAberto, bool existeUsuario, bool desenvolvimento,
                                  string? tokenConfigurado, string? tokenInformado)
    {
        if (cadastroAberto)
            return new(true);

        if (existeUsuario)
            return new(false, "O cadastro está fechado nesta edição: a conta do dono já existe.");

        // Primeiro acesso da edição Pessoal: cria a conta do dono.
        if (desenvolvimento)
            return new(true);

        if (string.IsNullOrEmpty(tokenConfigurado))
            return new(false, "Configure PragFy:TokenConfiguracaoInicial para criar a conta do dono.");

        return CryptographicEquals(tokenConfigurado, tokenInformado)
            ? new(true)
            : new(false, "Token de configuração inicial inválido.");
    }

    private static bool CryptographicEquals(string esperado, string? informado) =>
        informado is not null &&
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(esperado), System.Text.Encoding.UTF8.GetBytes(informado));

    /// <summary>Filtro dos endpoints do Identity: barra o /register quando a regra não permite.</summary>
    public static async ValueTask<object?> FiltrarCadastroAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var http = ctx.HttpContext;
        if (http.Request.Path.Value?.EndsWith("/register", StringComparison.OrdinalIgnoreCase) == true)
        {
            var sp = http.RequestServices;
            var decisao = Decidir(
                await sp.GetRequiredService<IFeatureManager>().IsEnabledAsync(Funcionalidades.CadastroAberto),
                await sp.GetRequiredService<UserManager<Usuario>>().Users.AnyAsync(http.RequestAborted),
                sp.GetRequiredService<IHostEnvironment>().IsDevelopment(),
                sp.GetRequiredService<IOptions<OpcoesPragFy>>().Value.TokenConfiguracaoInicial,
                http.Request.Headers["X-Token-Configuracao"].FirstOrDefault());

            if (!decisao.Permitido)
                return Results.Problem(decisao.Motivo, statusCode: StatusCodes.Status403Forbidden, title: "Cadastro fechado");
        }
        return await next(ctx);
    }
}
