using System.Text.RegularExpressions;
using PragFy.Domain.Usuarios;

namespace PragFy.Domain.Push;

/// <summary>Celular que recebe as notificações push de um usuário (token do Expo Push).</summary>
public sealed partial class Dispositivo : IDadoDoUsuario
{
    public const int TamanhoMaximoToken = 200;
    public const int TamanhoMaximoPlataforma = 10;

    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;

    /// <summary>Token do Expo, como "ExponentPushToken[xxxx]". Único: um celular pertence a uma conta por vez.</summary>
    public string Token { get; private set; } = null!;

    /// <summary>"android" ou "ios".</summary>
    public string Plataforma { get; private set; } = null!;

    public DateTimeOffset CriadoEm { get; private set; }

    /// <summary>Última vez que o app confirmou o token (a cada abertura com login).</summary>
    public DateTimeOffset VistoEm { get; private set; }

    private Dispositivo() { }

    public static Dispositivo Registrar(string usuarioId, string token, string plataforma, DateTimeOffset agora) =>
        new() { Id = Guid.CreateVersion7(), UsuarioId = usuarioId, Token = token, Plataforma = plataforma, CriadoEm = agora, VistoEm = agora };

    /// <summary>O mesmo celular voltou a confirmar o token, talvez com outra conta (saiu e entrou com outra).</summary>
    public void Confirmar(string usuarioId, string plataforma, DateTimeOffset agora)
    {
        UsuarioId = usuarioId;
        Plataforma = plataforma;
        VistoEm = agora;
    }

    public static bool TokenValido(string? token) =>
        token is { Length: <= TamanhoMaximoToken } && FormatoToken().IsMatch(token);

    public static bool PlataformaValida(string? plataforma) => plataforma is "android" or "ios";

    [GeneratedRegex(@"^Expo(nent)?PushToken\[[A-Za-z0-9_\-]+\]$")]
    private static partial Regex FormatoToken();
}

/// <summary>Uma notificação para um celular. <see cref="Link"/> é a rota do app que o toque abre.</summary>
public sealed record MensagemPush(string Token, string Titulo, string Texto, string? Link);

public enum ResultadoPush
{
    /// <summary>O serviço de push aceitou a mensagem (não garante que o celular recebeu).</summary>
    Enviado,

    /// <summary>O token não vale mais (app desinstalado ou permissão retirada): o dispositivo deve ser apagado.</summary>
    TokenInvalido,

    /// <summary>Outro erro só desta mensagem. Não é repetida.</summary>
    Falhou,
}

/// <summary>
/// Envio de notificações push. Os resultados vêm na mesma ordem das mensagens.
/// Falha da requisição inteira (rede, serviço fora do ar) lança exceção, para o envio ser tentado de novo.
/// </summary>
public interface IEnvioPush
{
    Task<IReadOnlyList<ResultadoPush>> EnviarAsync(IReadOnlyList<MensagemPush> mensagens, CancellationToken ct);
}
