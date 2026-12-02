using PragFy.Domain.Push;

namespace PragFy.Api.Tests;

/// <summary>Push de mentira: guarda o que seria enviado e simula token vencido e serviço fora do ar.</summary>
internal sealed class PushFalso : IEnvioPush
{
    private readonly Lock _trava = new();

    public List<MensagemPush> Enviadas { get; } = [];
    public HashSet<string> TokensInvalidos { get; } = [];
    public bool ForaDoAr { get; set; }

    public Task<IReadOnlyList<ResultadoPush>> EnviarAsync(IReadOnlyList<MensagemPush> mensagens, CancellationToken ct)
    {
        if (ForaDoAr)
            throw new HttpRequestException("Expo Push fora do ar");
        lock (_trava)
            Enviadas.AddRange(mensagens);
        return Task.FromResult<IReadOnlyList<ResultadoPush>>(
            mensagens.Select(m => TokensInvalidos.Contains(m.Token) ? ResultadoPush.TokenInvalido : ResultadoPush.Enviado).ToList());
    }

    public List<MensagemPush> Para(string token)
    {
        lock (_trava)
            return Enviadas.Where(m => m.Token == token).ToList();
    }
}
