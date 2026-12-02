# 0007 · Uso próprio e Open Finance pelo Meu Pluggy

**Status:** aceita · 12/2026 · substitui a [0004](0004-open-finance-pluggy.md)

## Contexto
O PragFy é um projeto real, mas, a princípio, para uso próprio: um usuário só, com os próprios dados financeiros. O plano pago da Pluggy, previsto na 0004, exige CNPJ, contrato e mensalidade, e não faz sentido nessa fase.

A Pluggy oferece o **Meu Pluggy**, um app gratuito para pessoas físicas conectarem os próprios bancos pelo Open Finance. Um desenvolvedor pode ler esses dados pela API da Pluggy, sem custo e sem due diligence, desde que sejam os próprios dados e para uso pessoal e não comercial. Fonte: [guia oficial](https://docs.pluggy.ai/en/docs/guides/meu-pluggy-personal-use).

## Decisão
- **Integração:** o back-end usa a API da Pluggy com as **credenciais pessoais** do dono (Client ID e Client Secret de uma aplicação no Dashboard da Pluggy), lendo os items criados pelo conector **MeuPluggy**.
- **Cliente:** cliente HTTP próprio (`ClientePluggy`), escrito a partir do OpenAPI oficial da Pluggy, atrás de `IOpenFinanceProvider`. O `Pluggy.SDK` foi avaliado no Marco 3, mas não documenta a renovação da API key nem as transações v2 com cursor.
- **Segredos:** as credenciais ficam no `dotnet user-secrets` no desenvolvimento e no Key Vault em produção.
- **Conexões:** os bancos são conectados no meu.pluggy.ai, não dentro do app. Os `itemId` são cadastrados no PragFy, porque a API não lista os items de uma conta Meu Pluggy.
- **Sincronização:** um job diário. Os webhooks entram quando a API tiver uma URL HTTPS pública.
- **Testes:** respostas da Pluggy simuladas. O conector Sandbox da Pluggy serve para testar sem dados reais.
- **App:** sem publicar nas lojas por enquanto. A instalação é pelo Expo Go ou por um build interno do EAS.

## Consequências
- **Custo:** zero, sem CNPJ nem contrato.
- **Atraso dos dados:** até um dia, porque o Meu Pluggy sincroniza a cada 24 horas e a atualização não pode ser forçada.
- **Limites:**
  - até 5 bancos;
  - a autorização vence em 1 ano e precisa ser refeita no Dashboard, com possível troca do `itemId`;
  - o Client Secret vence em 180 dias.
  
  O app avisa antes de cada vencimento.
- **Escopo:** o Meu Pluggy não serve para outros usuários. Ele vale só para a edição **Pessoal**. A edição **Comercial** usa outra implementação de `IOpenFinanceProvider` (plano pago da Pluggy, com o widget no app) e acrescenta a parte formal da LGPD. Ver [0008](0008-duas-edicoes.md).
