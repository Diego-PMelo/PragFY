using PragFy.Domain.OpenFinance;
using PragFy.Domain.Push;

namespace PragFy.Domain.Tests;

public class PushTests
{
    [Theory]
    [InlineData("ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]", true)]
    [InlineData("ExpoPushToken[abc_DEF-123]", true)]
    [InlineData("ExponentPushToken[]", false)]
    [InlineData("ExponentPushToken[a b]", false)]
    [InlineData("fcm-token-cru", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Aceita_so_token_do_expo(string? token, bool valido) =>
        Assert.Equal(valido, Dispositivo.TokenValido(token));

    [Fact]
    public void Token_gigante_nao_passa() =>
        Assert.False(Dispositivo.TokenValido($"ExponentPushToken[{new string('a', Dispositivo.TamanhoMaximoToken)}]"));

    [Fact]
    public void Aviso_merece_push_so_enquanto_novo_e_nao_lido()
    {
        var agora = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

        Assert.True(Notificacao.Criar("u", "a-classificar", "t", "x", null, agora.AddHours(-23)).MerecePush(agora));
        Assert.False(Notificacao.Criar("u", "a-classificar", "t", "x", null, agora.AddHours(-25)).MerecePush(agora));

        var lida = Notificacao.Criar("u", "a-classificar", "t", "x", null, agora);
        lida.MarcarLida(agora);
        Assert.False(lida.MerecePush(agora));
    }

    [Fact]
    public void Celular_confirmado_por_outra_conta_muda_de_dono()
    {
        var antes = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var d = Dispositivo.Registrar("antiga", "ExponentPushToken[a]", "android", antes);

        d.Confirmar("nova", "android", antes.AddDays(1));

        Assert.Equal("nova", d.UsuarioId);
        Assert.Equal(antes, d.CriadoEm);
        Assert.Equal(antes.AddDays(1), d.VistoEm);
    }
}
