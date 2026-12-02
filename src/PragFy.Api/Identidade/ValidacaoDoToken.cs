using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using PragFy.Infrastructure.Identidade;

namespace PragFy.Api.Identidade;

/// <summary>
/// O token bearer do Identity vale até expirar, mesmo que a conta seja apagada ou a senha trocada.
/// Este middleware confere, a cada requisição autenticada, se a conta ainda existe e se o
/// carimbo de segurança do token é o atual. Se não for, a requisição segue como anônima (401).
/// </summary>
public static class ValidacaoDoToken
{
    public static IApplicationBuilder UseValidacaoDoToken(this IApplicationBuilder app) =>
        app.Use(async (ctx, next) =>
        {
            if (ctx.User.Identity?.IsAuthenticated == true)
            {
                var usuarios = ctx.RequestServices.GetRequiredService<UserManager<Usuario>>();
                var usuario = await usuarios.GetUserAsync(ctx.User);
                var carimboDoToken = ctx.User.FindFirstValue(usuarios.Options.ClaimsIdentity.SecurityStampClaimType);

                var valido = usuario is not null &&
                             (!usuarios.SupportsUserSecurityStamp || carimboDoToken == await usuarios.GetSecurityStampAsync(usuario));

                if (!valido)
                    ctx.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
            await next(ctx);
        });
}
