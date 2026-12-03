# 0013 · Serviços online como destino próprio; Escolhas vira Outros

**Status:** aceita · 12/2026

## Contexto
Depois da [ADR 0012](0012-transacoes-pix-ted-e-emprestimo.md), o destino Escolhas ainda misturava coisas diferentes:
- o iFood pela NuPay e o bar pago no débito, juntos em "Delivery e lanches";
- streaming e serviços digitais (Google One, Claude), juntos em "Assinaturas";
- o Mercado Livre em "Outros gastos".

O dono quer separar o que dá para reconhecer com segurança. iFood, Uber, 99, Netflix e Mercado Livre são nacionais, e o nome vem sempre igual na fatura. Um bar ou pizzaria é da cidade, e o nome não diz o que é.

Ele também quer ver no extrato quanto foi para cada serviço, do mesmo jeito que já vê quanto foi para cada pessoa em PIX e TED.

## Decisão
1. **Um destino novo, Serviços** (grupo `servicos`), no Saiu, entre Contas da vida e Transações. As subcategorias são:
   - **Delivery:** iFood, 99 Food, Uber Eats, Rappi, Zé Delivery, Aiqfome, Keeta;
   - **Transporte por app:** Uber, 99, inDrive, Cabify;
   - **Streaming:** Netflix, Prime Video, Amazon Music, Spotify, Disney+, Max, Crunchyroll, YouTube, Twitch...;
   - **Apps e jogos:** Google One, Claude, ChatGPT, Discord, Steam, PlayStation, Google Play...;
   - **Compras online:** Mercado Livre, Shopee, Amazon, AliExpress, Shein, Temu, Magalu, Americanas, KaBuM!, Terabyte, Pichau, Casas Bahia, Ponto, Submarino, Fast Shop, Netshoes, Dafiti, Zattini, Girafa, Mobly e Wish.
2. **O serviço é reconhecido pelo nome** (`Servicos.Reconhecer`), antes da categoria da Pluggy. O nome do serviço não fica no banco: é calculado pela descrição e vai na resposta do extrato.
3. **No extrato, uma linha por serviço** em cada subcategoria, com a soma e a quantidade ("iFood · 18 pedidos"), que abre em cada compra.
4. **Escolhas vira "Outros".** Fica com o que sobrou: Restaurantes e lanches (o antigo "Delivery e lanches", agora só o que é pago na hora), Lazer, Vestuário, Outros gastos e Apostas. O dono vai dividir esse resto depois, com base no que sobrou.

## Consequências
- **Nos dados reais de junho a novembro, cerca de R$ 3.100 saem de Escolhas e vão para Serviços:**
  - iFood: R$ 1.330;
  - Streaming: R$ 665;
  - Apps e jogos: R$ 561;
  - Mercado Livre: R$ 535.
- **Ficam em Outros cerca de R$ 2.200:** compras no débito em lojas da cidade, bares e restaurantes, e lazer.
- **Um serviço digital sem nome conhecido**, que a Pluggy chama de "Digital services", vai para Apps e jogos e agrupa pela descrição. Um serviço novo entra com uma linha em `Servicos.cs`.
- **Um Pix para o iFood ou o Uber continua em Transações (PIX).** A regra da ADR 0012 vale para todo Pix.
- **A sincronização reaplica as regras no histórico,** então os meses antigos mudam sozinhos. A migration só cria o grupo e as categorias e renomeia as antigas. As ids `apps` e `assinaturas` continuam, agora em Serviços, e as regras do usuário seguem valendo.
- **As sugestões de economia da IA** passam a olhar também o grupo Serviços.
