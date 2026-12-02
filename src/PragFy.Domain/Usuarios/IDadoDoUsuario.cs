namespace PragFy.Domain.Usuarios;

/// <summary>
/// Marca uma entidade que pertence a um usuário. O banco filtra toda consulta dessas
/// entidades pelo usuário logado, mesmo na edição Pessoal (ADR 0008).
/// </summary>
public interface IDadoDoUsuario
{
    string UsuarioId { get; }
}

/// <summary>O usuário da requisição atual. Nulo quando ninguém está logado.</summary>
public interface IUsuarioAtual
{
    string? Id { get; }
}
