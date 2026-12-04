namespace PragFy.Domain.Usuarios;

/// <summary>
/// Marca uma entidade que pertence a um usuário. O banco filtra toda consulta dessas
/// entidades pelo usuário logado, mesmo na edição Pessoal (docs/decisoes.md #1).
/// </summary>
public interface IDadoDoUsuario
{
    string UsuarioId { get; }
}

/// <summary>Base das entidades de um usuário: o id (Guid v7, em ordem de criação) e o dono.</summary>
public abstract class DadoDoUsuario : IDadoDoUsuario
{
    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;

    /// <summary>Para o EF Core.</summary>
    protected DadoDoUsuario() { }

    protected DadoDoUsuario(string usuarioId)
    {
        Id = Guid.CreateVersion7();
        UsuarioId = usuarioId;
    }

    /// <summary>O dado passa a ser de outra conta (o celular que entrou com outra conta).</summary>
    protected void PassarPara(string usuarioId) => UsuarioId = usuarioId;
}

/// <summary>O usuário da requisição atual. Nulo quando ninguém está logado.</summary>
public interface IUsuarioAtual
{
    string? Id { get; }
}
