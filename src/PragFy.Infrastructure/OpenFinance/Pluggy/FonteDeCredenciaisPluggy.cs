using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Protecao;

namespace PragFy.Infrastructure.OpenFinance.Pluggy;

public enum OrigemCredenciais
{
    /// <summary>Cadastradas pela própria conta, no app.</summary>
    Conta = 1,

    /// <summary>As do servidor (Pluggy:ClientId/ClientSecret), que valem só para a conta do dono.</summary>
    Servidor = 2,
}

public sealed record CredenciaisResolvidas(CredenciaisPluggy Credenciais, OrigemCredenciais Origem, DateTimeOffset? AtualizadaEm);

/// <summary>De quem são as credenciais do Meu Pluggy na requisição (ou na tarefa) atual.</summary>
public interface IFonteDeCredenciaisPluggy
{
    /// <summary>Nulo quando a conta não tem credenciais. <see cref="SegredoIndisponivelException"/> quando o secret não abre.</summary>
    Task<CredenciaisResolvidas?> ResolverAsync(CancellationToken ct);
}

/// <summary>
/// De quem são as credenciais do Meu Pluggy na requisição (ou na tarefa) atual:
/// as que a conta cadastrou no app; sem elas, as do servidor, mas só para a conta do dono (a primeira criada).
/// Uma conta nunca lê bancos com a credencial de outra.
/// </summary>
public sealed class FonteDeCredenciaisPluggy(PragFyDbContext db, IUsuarioAtual usuario, IOptions<OpcoesPluggy> opcoes, CofreDeSegredos cofre)
    : IFonteDeCredenciaisPluggy
{
    public async Task<CredenciaisResolvidas?> ResolverAsync(CancellationToken ct)
    {
        if (usuario.Id is not { } usuarioId) return null;

        // Filtro por usuário: só a credencial desta conta
        var propria = await db.CredenciaisPluggy.AsNoTracking().SingleOrDefaultAsync(ct);
        if (propria is not null)
            return new(new(propria.ClientId, cofre.Abrir(propria.SecretProtegido, usuarioId)), OrigemCredenciais.Conta, propria.AtualizadaEm);

        if (opcoes.Value.Credenciais is { } doServidor && await EhODonoAsync(usuarioId, ct))
            return new(doServidor, OrigemCredenciais.Servidor, null);

        return null;
    }

    /// <summary>O dono do servidor é a conta criada primeiro.</summary>
    private async Task<bool> EhODonoAsync(string usuarioId, CancellationToken ct) =>
        await db.Users.OrderBy(u => u.CriadoEm).ThenBy(u => u.Id).Select(u => u.Id).FirstOrDefaultAsync(ct) == usuarioId;
}
