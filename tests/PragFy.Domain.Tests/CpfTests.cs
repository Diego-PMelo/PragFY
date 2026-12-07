using PragFy.Domain.Usuarios;

namespace PragFy.Domain.Tests;

public class CpfTests
{
    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("52998224725", "52998224725")]
    [InlineData(" 529 982 247 25 ", "52998224725")]
    public void Aceita_com_ou_sem_pontuacao(string texto, string esperado) => Assert.Equal(esperado, Cpf.Normalizar(texto));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("529.982.247-26")]   // dígito verificador errado
    [InlineData("111.111.111-11")]   // todos iguais passam na conta, mas não existem
    [InlineData("5299822472")]       // 10 dígitos
    [InlineData("529982247250")]     // 12 dígitos
    [InlineData("529a982247-25")]
    public void Recusa_o_que_nao_e_cpf(string? texto) => Assert.Null(Cpf.Normalizar(texto));
}
