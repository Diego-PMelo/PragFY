using System.Text;
using Microsoft.EntityFrameworkCore;

namespace PragFy.Infrastructure.Persistencia;

/// <summary>
/// Converte nomes de colunas, chaves e índices para snake_case (GrupoId → grupo_id),
/// o padrão do PostgreSQL. Os nomes das tabelas são definidos à mão no DbContext.
/// </summary>
internal static class NomesEmSnakeCase
{
    public static void Aplicar(ModelBuilder modelBuilder)
    {
        foreach (var entidade in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var propriedade in entidade.GetProperties())
                propriedade.SetColumnName(Converter(propriedade.Name));

            foreach (var chave in entidade.GetKeys())
                chave.SetName(Converter(chave.GetName()!));

            foreach (var fk in entidade.GetForeignKeys())
                fk.SetConstraintName(Converter(fk.GetConstraintName()!));

            foreach (var indice in entidade.GetIndexes())
                indice.SetDatabaseName(Converter(indice.GetDatabaseName()!));
        }
    }

    internal static string Converter(string nome)
    {
        var sb = new StringBuilder(nome.Length + 8);
        for (var i = 0; i < nome.Length; i++)
        {
            var c = nome[i];
            if (char.IsUpper(c))
            {
                var anteriorMinusculo = i > 0 && char.IsLower(nome[i - 1]);
                var proximoMinusculo = i + 1 < nome.Length && char.IsLower(nome[i + 1]);
                var anteriorMaiusculo = i > 0 && char.IsUpper(nome[i - 1]);
                if (i > 0 && nome[i - 1] != '_' && (anteriorMinusculo || (anteriorMaiusculo && proximoMinusculo)))
                    sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
