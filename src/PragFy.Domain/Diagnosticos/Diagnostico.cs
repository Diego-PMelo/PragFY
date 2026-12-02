using PragFy.Domain.Usuarios;

namespace PragFy.Domain.Diagnosticos;

/// <summary>
/// Diagnóstico financeiro do usuário: um por usuário, atualizado quando ele refaz as respostas.
/// O texto livre fica guardado já protegido (criptografado pela aplicação).
/// </summary>
public sealed class Diagnostico : IDadoDoUsuario
{
    public Guid Id { get; private set; }
    public string UsuarioId { get; private set; } = null!;

    public string Vinculo { get; private set; } = null!;
    public string Dependentes { get; private set; } = null!;
    public string GastoGrande { get; private set; } = null!;
    public string OutraDivida { get; private set; } = null!;
    public string Investe { get; private set; } = null!;
    public List<string> Objetivos { get; private set; } = [];
    public string ReacaoQueda { get; private set; } = null!;
    public string Experiencia { get; private set; } = null!;

    public decimal? RendaMensal { get; private set; }
    public decimal? CustoDeVidaMensal { get; private set; }
    public decimal? ReservaAtual { get; private set; }

    /// <summary>Texto livre criptografado. Nunca guarde o texto puro aqui.</summary>
    public string? TextoLivreProtegido { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    private Diagnostico() { }

    public static Diagnostico Criar(string usuarioId, RespostasDiagnostico respostas, string? textoLivreProtegido, DateTimeOffset agora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(usuarioId);
        var d = new Diagnostico { Id = Guid.CreateVersion7(), UsuarioId = usuarioId, CriadoEm = agora };
        d.Atualizar(respostas, textoLivreProtegido, agora);
        return d;
    }

    public void Atualizar(RespostasDiagnostico respostas, string? textoLivreProtegido, DateTimeOffset agora)
    {
        var erros = respostas.Validar();
        if (erros.Count > 0)
            throw new ArgumentException($"Respostas inválidas: {string.Join(", ", erros.Keys)}", nameof(respostas));

        Vinculo = respostas.Vinculo;
        Dependentes = respostas.Dependentes;
        GastoGrande = respostas.GastoGrande;
        OutraDivida = respostas.OutraDivida;
        Investe = respostas.Investe;
        Objetivos = [.. respostas.Objetivos];
        ReacaoQueda = respostas.ReacaoQueda;
        Experiencia = respostas.Experiencia;
        RendaMensal = respostas.RendaMensal;
        CustoDeVidaMensal = respostas.CustoDeVidaMensal;
        ReservaAtual = respostas.ReservaAtual;
        TextoLivreProtegido = textoLivreProtegido;
        AtualizadoEm = agora;
    }
}
