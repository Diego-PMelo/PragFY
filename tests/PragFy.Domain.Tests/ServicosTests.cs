using PragFy.Domain.Categorias;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Tests;

public class ServicosTests
{
    private static readonly Dictionary<(string, Direcao), string> SemRegras = new();

    [Theory]
    [InlineData("Compra no débito via NuPay - iFood", "Food delivery", CatalogoCategorias.DeliveryApp, "iFood")]
    [InlineData("IFD*IFOOD CLUB", "Food delivery", CatalogoCategorias.DeliveryApp, "iFood")]
    [InlineData("UBER* EATS", "Food delivery", CatalogoCategorias.DeliveryApp, "Uber Eats")]          // não é corrida
    [InlineData("99Food *Pedido", null, CatalogoCategorias.DeliveryApp, "99 Food")]
    [InlineData("UBER *TRIP HELP.UBER.COM", "Taxi and ride-hailing", CatalogoCategorias.TransporteApp, "Uber")]
    [InlineData("99APP *99POP", "Taxi and ride-hailing", CatalogoCategorias.TransporteApp, "99")]
    [InlineData("Amazon Music", "Digital services", CatalogoCategorias.Streaming, "Amazon Music")]  // o nome vale mais que a Pluggy
    [InlineData("AMAZONPRIMEBR", "Video streaming", CatalogoCategorias.Streaming, "Prime Video")]
    [InlineData("Amazon Ad Free for Pri", "Digital services", CatalogoCategorias.Streaming, "Prime Video")]
    [InlineData("EBN *CRUNCHYROLL", "Digital services", CatalogoCategorias.Streaming, "Crunchyroll")]
    [InlineData("DL*GOOGLE TWITCH", "Digital services", CatalogoCategorias.Streaming, "Twitch")]
    [InlineData("DL*GOOGLE YOUTUB", "Digital services", CatalogoCategorias.Streaming, "YouTube")]
    [InlineData("NETFLIX.COM", "Video streaming", CatalogoCategorias.Streaming, "Netflix")]
    [InlineData("Google One", "Digital services", CatalogoCategorias.AppsEJogos, "Google One")]
    [InlineData("ANTHROPIC* CLAUDE SUB", "Digital services", CatalogoCategorias.AppsEJogos, "Claude")]
    [InlineData("GOOGLE Loop Hero", "Digital services", CatalogoCategorias.AppsEJogos, "Google Play")]
    [InlineData("STEAMGAMES.COM", "Shopping", CatalogoCategorias.AppsEJogos, "Steam")]
    [InlineData("MERCADOLIVRE*MERCADOL", "Shopping", CatalogoCategorias.ComprasOnline, "Mercado Livre")]
    [InlineData("AMAZON MARKETPLACE", "Online shopping", CatalogoCategorias.ComprasOnline, "Amazon")]  // a loja, não o streaming
    [InlineData("SHOPEE *LOJA EXEMPLO", "Shopping", CatalogoCategorias.ComprasOnline, "Shopee")]
    [InlineData("KABUM COMERCIO ELETRONICO", "Shopping", CatalogoCategorias.ComprasOnline, "KaBuM!")]
    [InlineData("TERABYTESHOP*PEDIDO", "Shopping", CatalogoCategorias.ComprasOnline, "Terabyte")]
    [InlineData("PICHAU INFORMATICA", "Shopping", CatalogoCategorias.ComprasOnline, "Pichau")]
    [InlineData("CASAS BAHIA ONLINE", "Shopping", CatalogoCategorias.ComprasOnline, "Casas Bahia")]
    public void Servico_conhecido_vai_para_a_subcategoria_com_o_nome(string descricao, string? agregador, string categoria, string servico)
    {
        var t = CategorizacaoTests.Transacao(descricao, Direcao.Saida, agregador);

        Assert.Equal((categoria, OrigemCategoria.Agregador), Categorizador.Categorizar(t, SemRegras));
        Assert.Equal(servico, t.Servico);
        Assert.Equal(Destino.Servicos, Destinos.DaCategoria(categoria));
    }

    [Theory]
    [InlineData("Compra no débito - PIZZARIA DO BAIRRO", "Eating out", CatalogoCategorias.Restaurantes)]   // pizzaria da cidade fica em Outros
    [InlineData("Compra no débito - BAR DA ESQUINA", "Shopping", CatalogoCategorias.Restaurantes)]
    [InlineData("RPGTOKENIA", "Digital services", CatalogoCategorias.AppsEJogos)]                     // serviço digital sem nome conhecido
    [InlineData("Compra no débito - LOJA 99 CENTAVOS", "Shopping", "outros")]                           // "99" sozinho não é a 99
    [InlineData("Transferência enviada pelo Pix - IFOOD PAGO INSTITUICAO DE PAGAMENTO S A", "Services", CatalogoCategorias.PixSaida)]
    public void O_que_nao_e_um_servico_conhecido_nao_ganha_nome(string descricao, string agregador, string categoria)
    {
        var t = CategorizacaoTests.Transacao(descricao, Direcao.Saida, agregador);

        Assert.Equal(categoria, Categorizador.Categorizar(t, SemRegras).CategoriaId);
        if (categoria != CatalogoCategorias.PixSaida)
            Assert.Null(t.Servico);
        Assert.NotEqual(Destino.Servicos, Destinos.DaCategoria(CatalogoCategorias.Restaurantes));
    }

    [Fact]
    public void Estorno_do_servico_e_entrada_e_nao_vira_gasto()
    {
        var t = CategorizacaoTests.Transacao("Estorno iFood", Direcao.Entrada, "Food delivery");

        Assert.NotEqual(CatalogoCategorias.DeliveryApp, Categorizador.Categorizar(t, SemRegras).CategoriaId);
    }
}
