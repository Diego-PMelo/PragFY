using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace PragFy.Infrastructure.Protecao;

/// <summary>
/// Seção "Segredos": a chave que criptografa os segredos dos usuários (o Client Secret do Meu Pluggy).
/// Fica fora do banco (no .env da máquina, CHAVE_SEGREDOS), para que um backup do banco sozinho não abra os segredos.
/// </summary>
public sealed class OpcoesSegredos
{
    public const string Secao = "Segredos";

    /// <summary>32 bytes em Base64 (AES-256).</summary>
    public string? Chave { get; set; }

    /// <summary>Só no desenvolvimento e nos testes, quando nenhuma chave foi definida. Nunca em produção.</summary>
    public const string ChaveDeDesenvolvimento = "cHJhZ2Z5LWNoYXZlLWRlLWRlc2Vudm9sdmltZW50byE=";

    public bool Configurado => Ler() is not null;

    internal byte[]? Ler()
    {
        if (string.IsNullOrWhiteSpace(Chave)) return null;
        try
        {
            var bytes = Convert.FromBase64String(Chave.Trim());
            return bytes.Length == 32 ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

/// <summary>O segredo não pode ser guardado nem aberto (chave ausente, trocada ou texto adulterado).</summary>
public sealed class SegredoIndisponivelException(string mensagem, Exception? interna = null) : Exception(mensagem, interna);

/// <summary>
/// Criptografa segredos de usuário com AES-256-GCM. O texto cifrado fica ligado ao dono (dado associado):
/// copiar o segredo de uma conta para outra não abre.
/// </summary>
public sealed class CofreDeSegredos(IOptions<OpcoesSegredos> opcoes)
{
    private const string Versao = "v1.";
    private const int TamanhoNonce = 12;
    private const int TamanhoTag = 16;

    public bool Configurado => opcoes.Value.Configurado;

    public string Proteger(string segredo, string dono)
    {
        var chave = Chave();
        var texto = Encoding.UTF8.GetBytes(segredo);
        var saida = new byte[TamanhoNonce + TamanhoTag + texto.Length];
        var nonce = saida.AsSpan(0, TamanhoNonce);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(chave, TamanhoTag);
        aes.Encrypt(nonce, texto, saida.AsSpan(TamanhoNonce + TamanhoTag), saida.AsSpan(TamanhoNonce, TamanhoTag), Encoding.UTF8.GetBytes(dono));
        return Versao + Convert.ToBase64String(saida);
    }

    public string Abrir(string protegido, string dono)
    {
        var chave = Chave();
        if (!protegido.StartsWith(Versao, StringComparison.Ordinal))
            throw new SegredoIndisponivelException("Formato de segredo desconhecido.");
        try
        {
            var dados = Convert.FromBase64String(protegido[Versao.Length..]);
            var texto = new byte[dados.Length - TamanhoNonce - TamanhoTag];
            using var aes = new AesGcm(chave, TamanhoTag);
            aes.Decrypt(dados.AsSpan(0, TamanhoNonce), dados.AsSpan(TamanhoNonce + TamanhoTag), dados.AsSpan(TamanhoNonce, TamanhoTag), texto,
                Encoding.UTF8.GetBytes(dono));
            return Encoding.UTF8.GetString(texto);
        }
        catch (Exception e) when (e is CryptographicException or FormatException or OverflowException or ArgumentException)
        {
            throw new SegredoIndisponivelException("Não foi possível abrir o segredo: a chave do servidor (CHAVE_SEGREDOS) mudou ou o dado foi alterado.", e);
        }
    }

    private byte[] Chave() =>
        opcoes.Value.Ler() ?? throw new SegredoIndisponivelException(
            "O servidor não tem a chave para guardar segredos. Defina CHAVE_SEGREDOS no .env (o iniciar.cmd cria uma) e reinicie a API.");
}
