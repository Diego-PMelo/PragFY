using Microsoft.EntityFrameworkCore;

namespace PragFy.Infrastructure.Persistencia;

/// <summary>O que a conta tem um só (diagnóstico, credenciais do Meu Pluggy, leitura da IA): salvar de novo troca o que existe.</summary>
public static class RegistroUnico
{
    /// <summary>Atualiza o registro da conta logada ou, se ela ainda não tem, adiciona o que <paramref name="criar"/> devolve.</summary>
    public static async Task CriarOuAtualizarAsync<T>(this DbSet<T> tabela, Func<T> criar, Action<T> atualizar, CancellationToken ct)
        where T : class
    {
        if (await tabela.SingleOrDefaultAsync(ct) is { } existente) atualizar(existente);
        else tabela.Add(criar());
    }
}
