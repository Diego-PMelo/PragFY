using PragFy.Domain.Diagnosticos;

namespace PragFy.Domain.Tests;

public class RespostasDiagnosticoTests
{
    internal static RespostasDiagnostico Validas() => new(
        Vinculo: "clt", Dependentes: "1", GastoGrande: "nao", OutraDivida: "carne", Investe: "nao",
        Objetivos: ["sairdividas", "reserva"], ReacaoQueda: "venderia", Experiencia: "nunca",
        RendaMensal: 2350m, CustoDeVidaMensal: 2105.50m, ReservaAtual: 0m,
        TextoLivre: "Pago o mínimo do cartão e a dívida não diminui.");

    [Fact]
    public void Respostas_do_prototipo_sao_validas()
    {
        Assert.Empty(Validas().Validar());
    }

    [Fact]
    public void Valores_em_branco_sao_aceitos_antes_do_open_finance()
    {
        var r = Validas() with { RendaMensal = null, CustoDeVidaMensal = null, ReservaAtual = null, TextoLivre = null };
        Assert.Empty(r.Validar());
    }

    [Theory]
    [InlineData("vinculo")]
    [InlineData("dependentes")]
    [InlineData("gastoGrande")]
    [InlineData("outraDivida")]
    [InlineData("investe")]
    [InlineData("reacaoQueda")]
    [InlineData("experiencia")]
    public void Opcao_que_nao_existe_e_recusada(string campo)
    {
        var r = campo switch
        {
            "vinculo" => Validas() with { Vinculo = "xyz" },
            "dependentes" => Validas() with { Dependentes = "9" },
            "gastoGrande" => Validas() with { GastoGrande = "" },
            "outraDivida" => Validas() with { OutraDivida = "agiota" },
            "investe" => Validas() with { Investe = "cripto" },
            "reacaoQueda" => Validas() with { ReacaoQueda = "panico" },
            _ => Validas() with { Experiencia = "muita" },
        };

        Assert.Equal([campo], r.Validar().Keys);
    }

    [Fact]
    public void Precisa_de_ao_menos_um_objetivo_valido_e_sem_repeticao()
    {
        Assert.Contains("objetivos", (Validas() with { Objetivos = [] }).Validar().Keys);
        Assert.Contains("objetivos", (Validas() with { Objetivos = ["ficar-rico"] }).Validar().Keys);
        Assert.Contains("objetivos", (Validas() with { Objetivos = ["reserva", "reserva"] }).Validar().Keys);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10_000_001)]
    [InlineData(10.555)]
    public void Valores_negativos_enormes_ou_com_mais_de_2_casas_sao_recusados(double valor)
    {
        var r = Validas() with { RendaMensal = (decimal)valor };
        Assert.Equal(["rendaMensal"], r.Validar().Keys);
    }

    [Fact]
    public void Texto_livre_tem_limite_de_500_caracteres()
    {
        Assert.Empty((Validas() with { TextoLivre = new string('a', 500) }).Validar());
        Assert.Equal(["textoLivre"], (Validas() with { TextoLivre = new string('a', 501) }).Validar().Keys);
    }

    [Fact]
    public void Diagnostico_nao_aceita_respostas_invalidas()
    {
        Assert.Throws<ArgumentException>(() =>
            Diagnostico.Criar("usuario-1", Validas() with { Vinculo = "xyz" }, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Diagnostico_guarda_as_respostas_e_o_texto_ja_protegido()
    {
        var agora = DateTimeOffset.UtcNow;
        var d = Diagnostico.Criar("usuario-1", Validas(), "texto-cifrado", agora);

        Assert.Equal("usuario-1", d.UsuarioId);
        Assert.Equal(["sairdividas", "reserva"], d.Objetivos);
        Assert.Equal(2105.50m, d.CustoDeVidaMensal);
        Assert.Equal("texto-cifrado", d.TextoLivreProtegido);
        Assert.Equal(agora, d.AtualizadoEm);
    }
}
