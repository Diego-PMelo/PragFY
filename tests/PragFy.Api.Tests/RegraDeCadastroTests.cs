using PragFy.Api.Edicoes;

namespace PragFy.Api.Tests;

public class RegraDeCadastroTests
{
    [Fact]
    public void Comercial_com_cadastro_aberto_sempre_permite()
    {
        Assert.True(RegraDeCadastro.Decidir(cadastroAberto: true, existeUsuario: true, desenvolvimento: false, null, null).Permitido);
    }

    [Fact]
    public void Pessoal_com_dono_ja_criado_recusa()
    {
        Assert.False(RegraDeCadastro.Decidir(false, existeUsuario: true, desenvolvimento: true, null, null).Permitido);
    }

    [Fact]
    public void Pessoal_no_desenvolvimento_permite_criar_o_dono()
    {
        Assert.True(RegraDeCadastro.Decidir(false, existeUsuario: false, desenvolvimento: true, null, null).Permitido);
    }

    [Fact]
    public void Pessoal_fora_do_desenvolvimento_exige_token_configurado_e_correto()
    {
        Assert.False(RegraDeCadastro.Decidir(false, false, desenvolvimento: false, tokenConfigurado: null, tokenInformado: "x").Permitido);
        Assert.False(RegraDeCadastro.Decidir(false, false, false, "segredo-certo", null).Permitido);
        Assert.False(RegraDeCadastro.Decidir(false, false, false, "segredo-certo", "errado").Permitido);
        Assert.True(RegraDeCadastro.Decidir(false, false, false, "segredo-certo", "segredo-certo").Permitido);
    }
}
