using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PragFy.Infrastructure.Identidade;

namespace PragFy.Api.Tests;

internal sealed record TokenResposta(string TokenType, string AccessToken, long ExpiresIn, string RefreshToken);

internal static class ApiCliente
{
    public const string Senha = "senha-de-teste-123";

    /// <summary>Cria a conta direto no banco (sem passar pela regra de cadastro) e devolve um cliente logado.</summary>
    public static async Task<HttpClient> CriarUsuarioLogadoAsync(PragFyApiFactory factory, string email)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var r = await usuarios.CreateAsync(new Usuario { UserName = email, Email = email }, Senha);
            Assert.True(r.Succeeded, string.Join("; ", r.Errors.Select(e => e.Description)));
        }
        return await LogarAsync(factory, email);
    }

    public static async Task<HttpClient> LogarAsync(PragFyApiFactory factory, string email)
    {
        var client = factory.CreateClient();
        var resposta = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Senha });
        resposta.EnsureSuccessStatusCode();
        var token = await resposta.Content.ReadFromJsonAsync<TokenResposta>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }
}
