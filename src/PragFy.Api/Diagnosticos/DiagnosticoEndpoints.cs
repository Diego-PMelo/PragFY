using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Diagnosticos;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Protecao;

namespace PragFy.Api.Diagnosticos;

public sealed record OpcoesDiagnosticoResposta(
    IReadOnlyList<Opcao> Vinculo,
    IReadOnlyList<Opcao> Dependentes,
    IReadOnlyList<Opcao> GastoGrande,
    IReadOnlyList<Opcao> OutraDivida,
    IReadOnlyList<Opcao> Investe,
    IReadOnlyList<Opcao> Objetivos,
    IReadOnlyList<Opcao> ReacaoQueda,
    IReadOnlyList<Opcao> Experiencia,
    int TamanhoMaximoTextoLivre);

public sealed record DiagnosticoResposta(
    string Vinculo,
    string Dependentes,
    string GastoGrande,
    string OutraDivida,
    string Investe,
    IReadOnlyList<string> Objetivos,
    string ReacaoQueda,
    string Experiencia,
    decimal? RendaMensal,
    decimal? CustoDeVidaMensal,
    decimal? ReservaAtual,
    string? TextoLivre,
    DateTimeOffset AtualizadoEm);

public static class DiagnosticoEndpoints
{
    public static IEndpointRouteBuilder MapDiagnostico(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/diagnostico").WithTags("Diagnóstico");

        g.MapGet("/opcoes", ObterOpcoes)
            .WithName("ObterOpcoesDiagnostico")
            .WithSummary("Opções de cada pergunta do diagnóstico")
            .AllowAnonymous();

        g.MapGet("/", ObterAsync)
            .WithName("ObterDiagnostico")
            .WithSummary("Diagnóstico do usuário logado (404 se ainda não respondeu)")
            .RequireAuthorization();

        g.MapPut("/", SalvarAsync)
            .WithName("SalvarDiagnostico")
            .WithSummary("Cria ou atualiza o diagnóstico do usuário logado")
            .RequireAuthorization();

        return app;
    }

    private static OpcoesDiagnosticoResposta ObterOpcoes() => new(
        OpcoesDiagnostico.Vinculo, OpcoesDiagnostico.Dependentes, OpcoesDiagnostico.GastoGrande,
        OpcoesDiagnostico.OutraDivida, OpcoesDiagnostico.Investe, OpcoesDiagnostico.Objetivos,
        OpcoesDiagnostico.ReacaoQueda, OpcoesDiagnostico.Experiencia, RespostasDiagnostico.TamanhoMaximoTextoLivre);

    private static async Task<Results<Ok<DiagnosticoResposta>, NotFound>> ObterAsync(PragFyDbContext db, ProtecaoDeTexto protecao, CancellationToken ct)
    {
        // O filtro por usuário do DbContext garante que só o diagnóstico de quem está logado aparece.
        var d = await db.Diagnosticos.AsNoTracking().SingleOrDefaultAsync(ct);
        return d is null ? TypedResults.NotFound() : TypedResults.Ok(Mapear(d, protecao));
    }

    private static async Task<Results<Ok<DiagnosticoResposta>, ValidationProblem>> SalvarAsync(
        RespostasDiagnostico respostas, PragFyDbContext db, IUsuarioAtual usuario,
        ProtecaoDeTexto protecao, TimeProvider relogio, CancellationToken ct)
    {
        var erros = respostas.Validar();
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var textoProtegido = protecao.ProtegerTextoLivre(respostas.TextoLivre);
        var agora = relogio.GetUtcNow();
        var existente = await db.Diagnosticos.SingleOrDefaultAsync(ct);

        if (existente is null)
            db.Diagnosticos.Add(Diagnostico.Criar(usuario.Id!, respostas, textoProtegido, agora));
        else
            existente.Atualizar(respostas, textoProtegido, agora);

        await db.SaveChangesAsync(ct);

        var salvo = await db.Diagnosticos.AsNoTracking().SingleAsync(ct);
        return TypedResults.Ok(Mapear(salvo, protecao));
    }

    private static DiagnosticoResposta Mapear(Diagnostico d, ProtecaoDeTexto protecao) => new(
        d.Vinculo, d.Dependentes, d.GastoGrande, d.OutraDivida, d.Investe, d.Objetivos,
        d.ReacaoQueda, d.Experiencia, d.RendaMensal, d.CustoDeVidaMensal, d.ReservaAtual,
        protecao.AbrirTextoLivre(d.TextoLivreProtegido), d.AtualizadoEm);
}
