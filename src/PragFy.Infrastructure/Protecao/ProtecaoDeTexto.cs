using Microsoft.AspNetCore.DataProtection;

namespace PragFy.Infrastructure.Protecao;

/// <summary>
/// Criptografa textos sensíveis antes de irem para o banco (ASP.NET Data Protection).
/// As chaves ficam na tabela <c>chaves_protecao_dados</c>; em produção, protegidas pelo Key Vault.
/// </summary>
public sealed class ProtecaoDeTexto(IDataProtectionProvider provedor)
{
    private readonly IDataProtector _textoLivre = provedor.CreateProtector("PragFy.Diagnostico.TextoLivre.v1");

    public string? ProtegerTextoLivre(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : _textoLivre.Protect(texto.Trim());

    public string? AbrirTextoLivre(string? protegido) =>
        protegido is null ? null : _textoLivre.Unprotect(protegido);

    private readonly IDataProtector _leituraIA = provedor.CreateProtector("PragFy.IA.Leitura.v1");

    public string ProtegerLeitura(string json) => _leituraIA.Protect(json);

    public string AbrirLeitura(string protegido) => _leituraIA.Unprotect(protegido);
}
