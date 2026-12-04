using System.Text.RegularExpressions;
using PragFy.Domain.OpenFinance;

namespace PragFy.Domain.Categorias;

/// <summary>Um serviço online reconhecido: o nome para mostrar e a subcategoria de Serviços.</summary>
public sealed record Servico(string Nome, string CategoriaId);

/// <summary>
/// Serviços online conhecidos, reconhecidos pela descrição: são nacionais e o nome vem sempre igual, ao contrário de um bar
/// ou pizzaria da cidade. No extrato, as compras do mesmo serviço viram uma linha.
/// </summary>
public static partial class Servicos
{
    private sealed record Conhecido(string Nome, string CategoriaId, string[] Termos);

    /// <summary>A ordem importa: "uber eats" antes de "uber", "amazon music" e "amazon prime" antes de "amazon".</summary>
    private static readonly Conhecido[] Conhecidos =
    [
        // Delivery
        new("iFood", CatalogoCategorias.DeliveryApp, ["ifood", "ifd ifood"]),
        new("Uber Eats", CatalogoCategorias.DeliveryApp, ["uber eats", "ubereats"]),
        new("Rappi", CatalogoCategorias.DeliveryApp, ["rappi"]),
        new("Zé Delivery", CatalogoCategorias.DeliveryApp, ["ze delivery", "zedelivery"]),
        new("Aiqfome", CatalogoCategorias.DeliveryApp, ["aiqfome"]),
        new("Keeta", CatalogoCategorias.DeliveryApp, ["keeta"]),

        // Transporte
        new("Uber", CatalogoCategorias.TransporteApp, ["uber"]),
        new("inDrive", CatalogoCategorias.TransporteApp, ["indrive", "in drive", "indriver"]),
        new("Cabify", CatalogoCategorias.TransporteApp, ["cabify"]),

        // Streaming
        new("Netflix", CatalogoCategorias.Streaming, ["netflix"]),
        new("Amazon Music", CatalogoCategorias.Streaming, ["amazon music", "amazonmusic"]),
        new("Prime Video", CatalogoCategorias.Streaming, ["amazon prime", "amazonprime", "amazonprimebr", "prime video", "primevideo", "amazon ad free"]),
        new("Spotify", CatalogoCategorias.Streaming, ["spotify"]),
        new("Deezer", CatalogoCategorias.Streaming, ["deezer"]),
        new("Disney+", CatalogoCategorias.Streaming, ["disney", "disneyplus"]),
        new("Max", CatalogoCategorias.Streaming, ["hbo", "hbomax", "hbo max"]),
        new("Globoplay", CatalogoCategorias.Streaming, ["globoplay"]),
        new("Paramount+", CatalogoCategorias.Streaming, ["paramount"]),
        new("Crunchyroll", CatalogoCategorias.Streaming, ["crunchyroll", "crunchyro"]),
        new("YouTube", CatalogoCategorias.Streaming, ["youtube", "youtub", "youtube premium"]),
        new("Twitch", CatalogoCategorias.Streaming, ["twitch"]),
        new("Meli+", CatalogoCategorias.Streaming, ["melimais", "meli mais"]),

        // Apps e jogos
        new("Google One", CatalogoCategorias.AppsEJogos, ["google one"]),
        new("Claude", CatalogoCategorias.AppsEJogos, ["anthropic", "claude ai"]),
        new("ChatGPT", CatalogoCategorias.AppsEJogos, ["openai", "chatgpt"]),
        new("Discord", CatalogoCategorias.AppsEJogos, ["discord"]),
        new("Apple", CatalogoCategorias.AppsEJogos, ["icloud", "apple com bill", "apple com"]),
        new("Microsoft", CatalogoCategorias.AppsEJogos, ["microsoft", "msft"]),
        new("Adobe", CatalogoCategorias.AppsEJogos, ["adobe"]),
        new("Canva", CatalogoCategorias.AppsEJogos, ["canva"]),
        new("Duolingo", CatalogoCategorias.AppsEJogos, ["duolingo"]),
        new("Steam", CatalogoCategorias.AppsEJogos, ["steam", "steampowered", "steamgames"]),
        new("Nuuvem", CatalogoCategorias.AppsEJogos, ["nuuvem"]),
        new("PlayStation", CatalogoCategorias.AppsEJogos, ["playstation", "sony playstation"]),
        new("Xbox", CatalogoCategorias.AppsEJogos, ["xbox"]),
        new("Nintendo", CatalogoCategorias.AppsEJogos, ["nintendo"]),
        // Depois de Google One, YouTube e Twitch: o resto do "GOOGLE *..." é compra na Google Play
        new("Google Play", CatalogoCategorias.AppsEJogos, ["google"]),

        // Compras online
        new("Mercado Livre", CatalogoCategorias.ComprasOnline, ["mercadolivre", "mercado livre"]),
        new("Shopee", CatalogoCategorias.ComprasOnline, ["shopee", "shpp"]),
        new("Amazon", CatalogoCategorias.ComprasOnline, ["amazon", "amazon br", "amazonbr", "amazon marketplace"]),
        new("AliExpress", CatalogoCategorias.ComprasOnline, ["aliexpress"]),
        new("Shein", CatalogoCategorias.ComprasOnline, ["shein"]),
        new("Temu", CatalogoCategorias.ComprasOnline, ["temu"]),
        new("Magalu", CatalogoCategorias.ComprasOnline, ["magalu", "magazine luiza", "magazineluiza"]),
        new("Americanas", CatalogoCategorias.ComprasOnline, ["americanas"]),
        new("KaBuM!", CatalogoCategorias.ComprasOnline, ["kabum"]),
        new("Terabyte", CatalogoCategorias.ComprasOnline, ["terabyte", "terabyteshop", "terabyte shop"]),
        new("Pichau", CatalogoCategorias.ComprasOnline, ["pichau"]),
        new("Casas Bahia", CatalogoCategorias.ComprasOnline, ["casas bahia", "casasbahia"]),
        new("Ponto", CatalogoCategorias.ComprasOnline, ["pontofrio", "ponto frio"]),
        new("Submarino", CatalogoCategorias.ComprasOnline, ["submarino"]),
        new("Fast Shop", CatalogoCategorias.ComprasOnline, ["fast shop", "fastshop"]),
        new("Netshoes", CatalogoCategorias.ComprasOnline, ["netshoes"]),
        new("Dafiti", CatalogoCategorias.ComprasOnline, ["dafiti"]),
        new("Zattini", CatalogoCategorias.ComprasOnline, ["zattini"]),
        new("Girafa", CatalogoCategorias.ComprasOnline, ["girafa"]),
        new("Mobly", CatalogoCategorias.ComprasOnline, ["mobly"]),
        new("Wish", CatalogoCategorias.ComprasOnline, ["wish"]),
    ];

    /// <summary>O serviço da descrição ("Compra no débito via NuPay - iFood", "UBER *TRIP", "DL*GOOGLE YOUTUB"), ou nulo.</summary>
    public static Servico? Reconhecer(string descricao)
    {
        // A chave normalizada perde os números, então a 99 é reconhecida na descrição original
        var noventaENove = NoventaENove().Match(descricao);
        if (noventaENove.Success)
            return noventaENove.Groups[1].Value.Equals("food", StringComparison.OrdinalIgnoreCase)
                ? new("99 Food", CatalogoCategorias.DeliveryApp)
                : new("99", CatalogoCategorias.TransporteApp);

        var texto = BuscaDeTermos.Preparar(descricao);
        // Bancos dos serviços: o Pix para o iFood Pago é para um restaurante da cidade que recebe por ele, não para o app
        if (NaoSaoOServico.Any(t => BuscaDeTermos.Contem(texto, t))) return null;
        var s = Conhecidos.FirstOrDefault(c => c.Termos.Any(t => BuscaDeTermos.Contem(texto, t)));
        return s is null ? null : new(s.Nome, s.CategoriaId);
    }

    private static readonly string[] NaoSaoOServico = ["ifood pago"];

    [GeneratedRegex(@"(?<![\d,.])\b99\s*\*?\s*(food|app|pop|taxi|taxis|tecnologia|moto)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NoventaENove();
}
