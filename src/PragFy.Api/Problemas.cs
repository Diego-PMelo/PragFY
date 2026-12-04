using Microsoft.AspNetCore.Http.HttpResults;

namespace PragFy.Api;

/// <summary>As respostas de erro que os endpoints repetem.</summary>
public static class Problemas
{
    /// <summary>400 com a mensagem de um campo, como o app mostra embaixo dele.</summary>
    public static ValidationProblem Campo(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    /// <summary>Outro status, com título e detalhe.</summary>
    public static ProblemHttpResult Status(int status, string titulo, string detalhe) =>
        TypedResults.Problem(detalhe, statusCode: status, title: titulo);

    /// <summary>503 quando a Pluggy não responde ou a conta não tem credenciais.</summary>
    public static ProblemHttpResult OpenFinanceIndisponivel(string detalhe) =>
        Status(StatusCodes.Status503ServiceUnavailable, "Open Finance indisponível", detalhe);

    /// <summary>404 de quem ainda não respondeu o diagnóstico.</summary>
    public static ProblemHttpResult SemDiagnostico(string detalhe) => Status(StatusCodes.Status404NotFound, "Sem diagnóstico", detalhe);
}
