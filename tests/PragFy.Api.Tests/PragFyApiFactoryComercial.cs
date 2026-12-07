using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Infrastructure.OpenFinance.Belvo;

namespace PragFy.Api.Tests;

/// <summary>A API na edição Comercial: o provider da Belvo de verdade, falando com a <see cref="BelvoFalsa"/>.</summary>
public sealed class PragFyApiFactoryComercial : PragFyApiFactory
{
    public const string TokenWebhook = "token-do-webhook-de-teste";

    internal BelvoFalsa Belvo { get; } = new();

    protected override bool UsarOpenFinanceFalso => false;

    protected override void Configurar(IWebHostBuilder builder)
    {
        builder.UseSetting("PragFy:Edicao", "Comercial");
        builder.UseSetting("FeatureManagement:ConexaoPorWidget", "true");
        builder.UseSetting("Belvo:SecretId", "id-de-teste");
        builder.UseSetting("Belvo:SecretPassword", "senha-de-teste");
        builder.UseSetting("Belvo:TokenWebhook", TokenWebhook);
        builder.UseSetting("Belvo:UrlPublica", "https://api.pragfy.test");
    }

    protected override void ConfigurarServicos(IServiceCollection s) =>
        s.AddHttpClient<ClienteBelvo>().ConfigurePrimaryHttpMessageHandler(() => Belvo);
}
