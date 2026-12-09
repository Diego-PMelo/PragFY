# Arquitetura do PragFy

O PragFy conecta as contas do usuário pelo Open Finance, entende a situação real dele com IA e monta o plano da fase em que ele está:

1. sair do vermelho;
2. criar um colchão;
3. investir.

Este documento descreve como o app real é construído. As decisões em vigor e os motivos de cada uma estão em [`decisoes.md`](decisoes.md).

## Duas edições: Pessoal em uso, Comercial começando

O PragFy terá duas edições, na **mesma base de código**:

| | **Pessoal** (em uso) | **Comercial** (primeira versão) |
|---|---|---|
| Para quem | O dono e quem ele deixar entrar no servidor (pelo Tailscale), cada um com o próprio Meu Pluggy | Qualquer pessoa |
| Open Finance | [Meu Pluggy](#open-finance-meu-pluggy), gratuito, com as credenciais de cada conta e os `itemId` cadastrados | Também o Meu Pluggy, de cada pessoa, até haver um agregador comercial ([decisão 10](decisoes.md#10-meu-pluggy-o-agregador-das-duas-edições)) |
| Cadastro | Aberto para quem alcança o servidor ([decisão 4](decisoes.md#4-cada-conta-com-o-próprio-meu-pluggy-e-cadastro-aberto)); com `CADASTRO_ABERTO=false`, só a conta do dono | Aberto, com confirmação de e-mail e recuperação de senha |
| Distribuição | APK de Android pelo build interno do EAS | App Store e Google Play |
| Privacidade | Proteção técnica dos dados | A técnica e mais a parte formal da LGPD: termos, política, consentimentos, encarregado de dados |
| Cobrança | Não há | Assinatura, a definir |
| Hospedagem | No PC do dono, em Docker Compose, acessada pelo Tailscale ([decisão 2](decisoes.md#2-edição-pessoal-no-pc-do-dono)) | Azure for Students, sem custo, com a mesma imagem da API ([decisão 3](decisoes.md#3-edição-comercial-no-azure-brazil-south-sem-custo)) |

**Só a edição Pessoal é desenvolvida agora.** As regras abaixo já valem para ela, para que a Comercial reaproveite o máximo:

1. **Uma base de código, com a edição definida por configuração.** Nada de fork ou de branch por edição.
   - **API:** a chave `Edicao` (`Pessoal` ou `Comercial`) no appsettings e feature flags ([Microsoft.FeatureManagement](https://learn.microsoft.com/azure/azure-app-configuration/feature-management-dotnet-reference)) ligam e desligam o que muda.
   - **App:** variantes de build no `app.config.ts` (`APP_VARIANT`), cada uma com nome, ícone e identificador próprios. Assim as duas podem conviver no mesmo celular.
2. **Dados sempre por usuário.** Toda tabela com dados de usuário tem `usuario_id`, e toda consulta filtra pelo usuário logado (`IUsuarioAtual` e filtros globais do EF Core), mesmo com um usuário só. Nada de "o usuário" fixo no código ou numa configuração global: os `itemId`, por exemplo, ficam em `conexoes`, ligados ao usuário.
3. **O que muda entre as edições fica atrás de interfaces.**
   - `IOpenFinanceProvider`: Meu Pluggy na Pessoal; na Comercial, o agregador que for escolhido.
   - Fluxo de nova conexão: o widget da Pluggy no conector MeuPluggy devolve o `itemId`, e o app o cadastra.
   
   O domínio e as telas de dados (gastos, plano, IA) não sabem qual edição está rodando.
4. **Login completo desde o início.** ASP.NET Core Identity, com o cadastro aberto desligado por configuração na Pessoal. Na Comercial, basta ligá-lo.
5. **Base de privacidade pronta.** Já entram na Pessoal:
   - apagar a conta e todos os dados dela pelo app. Na Pessoal, a exportação é o backup do banco; a exportação pelo app entra na Comercial;
   - logs sem dados pessoais;
   - criptografia dos campos sensíveis.
   
   Na Comercial, soma-se só a parte formal.
6. **Custo por usuário medido.** O uso da Claude API (tokens) é registrado por usuário. Isso dá base para precificar a Comercial.
7. **Sem antecipar o resto.** Cobrança, painel administrativo e publicação nas lojas não são construídos agora. Só não se fecha o caminho para eles.

## Regras do produto que a arquitetura protege

- **Toda transação tem categoria.** O que chega sem uma fica pendente, e o usuário recebe uma notificação para classificar.
- **Quem faz as contas é o código, nunca a IA.** Saldos, juros, simulação de quitação, prazos das metas e proporções saem do domínio em C#, que tem testes. A IA recebe esses números prontos e explica, interpreta e sugere.
- **O PragFy não indica produtos financeiros.** Ele mostra só proporções por classe, caminhos e explicações. Essa regra também mantém o app fora da consultoria de valores mobiliários (Resolução CVM 19/2021).
- **Os dados ficam no Brasil e com o mínimo necessário** (LGPD).

## Visão geral

```
 App PragFy (Expo: Android · iOS · Web)
        │ HTTPS + token bearer
        ▼
 API PragFy (.NET 10 · ASP.NET Core) ──► PostgreSQL
   │  domínio: fases, plano de dívidas, reserva, carteira
   │  jobs em segundo plano (Hangfire): sincronizar, categorizar, análise mensal, push
   ├──► Pluggy, via Meu Pluggy (Open Finance) ◄── webhooks (só na Comercial)
   ├──► Claude API (IA)
   ├──► API aberta do Banco Central (Olinda: taxas de juros por instituição)
   └──► Expo Push (notificações)
```

É um **monolito modular**: um deploy só, com os módulos separados por pasta e por projeto. Para um time pequeno, isso é mais rápido de desenvolver e mais barato de operar do que microsserviços. Um módulo só vira serviço separado se um dia houver motivo medido para isso.

## Repositório

```
apps/mobile/                 App Expo (Android, iOS e web)
src/PragFy.Api/              Endpoints HTTP, autenticação, OpenAPI e o Dockerfile da API
src/PragFy.Domain/           Regras puras, sem banco nem rede
src/PragFy.Infrastructure/   EF Core + PostgreSQL e clientes externos (Pluggy, Claude, Bacen, Expo Push)
src/PragFy.AppHost/          .NET Aspire: sobe tudo no desenvolvimento
src/PragFy.ServiceDefaults/  Telemetria, health checks e resiliência compartilhados
tests/                       Testes do domínio e da API
deploy/pessoal/              Docker Compose, .env e scripts de backup da edição Pessoal
prototipo/                   Protótipo navegável usado na fase de prototipação
docs/                        Este documento e as decisões
```

## Front: React Native + Expo (TypeScript)

O mesmo código gera o app Android, o iOS e a versão web.

| Peça | Para quê |
|---|---|
| **Expo Router** | Rotas por arquivo em `apps/mobile/src/app/`. Cada tela do protótipo vira uma rota. |
| **TanStack Query** | Chamadas à API, cache e atualização dos dados. |
| **Cliente gerado do OpenAPI** | Os tipos do front saem do OpenAPI da API, então front e back nunca divergem. |
| **React Hook Form + Zod** | Formulários do diagnóstico. |
| **Zustand** | Estado local pequeno: sessão e preferências. |
| **NativeWind** | Estilos com classes no estilo Tailwind. As cores vêm do protótipo. |
| **react-native-gifted-charts** | Gráficos: simulação das dívidas e gastos por categoria. |
| **Tela de conexões** | Status de cada banco conectado, data da última sincronização e validade da autorização. Os bancos são conectados no meu.pluggy.ai; "Conectar meus bancos" abre o widget da Pluggy, a pessoa autoriza o PragFy no Meu Pluggy e o app cadastra o item sozinho. Sem a chave de acesso, o botão leva ao assistente de 3 passos. |
| **expo-notifications** | Push do "A classificar" e dos avisos de autorização vencendo. |
| **expo-secure-store + expo-local-authentication** | Tokens guardados com segurança e desbloqueio por biometria. |
| **EAS Build + `app.config.ts`** | Gera o app por variante: `pessoal` para instalar no celular do dono e, mais tarde, `loja` para publicar (EAS Submit). |
| **Configuração vinda da API** | O app lê a edição e as funcionalidades ligadas em `GET /api/config` e esconde o que não vale para a edição, como o cadastro aberto ou o widget de conexão. |

## Back: .NET 10 + ASP.NET Core

- **`PragFy.Domain`** tem só C# puro e testável, sem acesso a banco ou rede:
  - fases;
  - simulação mês a mês da quitação (pelo maior juros ou pela menor dívida, com ou sem o 13º);
  - metas da reserva;
  - proporções da carteira;
  - categorias e grupos.
  
  Essas regras hoje estão em JavaScript no protótipo (`prototipo/js/screens.js` e `prototipo/js/data.js`) e vão para cá com testes.
- **`PragFy.Infrastructure`:**
  - `PragFyDbContext` (EF Core + Npgsql) e as migrations;
  - cliente HTTP da Pluggy (`ClientePluggy`), escrito a partir do [OpenAPI oficial](https://docs.pluggy.ai/openapi/pluggy-api.json), atrás de `IOpenFinanceProvider`. Foi preferido ao `Pluggy.SDK` porque a API usada é pequena e o SDK não documenta a renovação da API key nem as transações v2 com cursor:
    - `MeuPluggyProvider` na edição Pessoal;
    - mais tarde, o provider do agregador da Comercial;
    - a escolha é feita na inicialização, pela configuração `Edicao`;
  - cliente da Claude API;
  - cliente da API Olinda do Bacen (`JurosBacen`, atrás de `IJurosDeMercado`), com cache de 12 horas;
  - `ServicoPlano`: monta a situação financeira do usuário para o plano.
- **`PragFy.Api`:**
  - endpoints;
  - autenticação com **ASP.NET Core Identity** e tokens bearer, nas rotas `/api/auth/login`, `/api/auth/refresh` e `/api/auth/register`:
    - **Cadastro na Pessoal:** aberto por padrão (`CadastroAberto`), porque o servidor só é alcançável pelo Tailscale e cada conta lê só o próprio Meu Pluggy ([decisão 4](decisoes.md#4-cada-conta-com-o-próprio-meu-pluggy-e-cadastro-aberto)). Depois de criar a conta, o app pede as credenciais do Meu Pluggy dela. Com `CADASTRO_ABERTO=false`, vale a regra antiga: o `/api/auth/register` aceita **uma** conta, a do dono, e depois responde 403. Nesse modo, fora do desenvolvimento, o primeiro cadastro exige o header `X-Token-Configuracao` com o valor de `PragFy:TokenConfiguracaoInicial`.
    - **Senha:** mínimo de 10 caracteres, sem regras de composição (NIST SP 800-63B), e bloqueio após 5 tentativas erradas.
    - **Validação do token a cada requisição:** o token deixa de valer se a conta for apagada ou se o carimbo de segurança mudar, por exemplo numa troca de senha.
    - **Chaves de criptografia** (tokens e texto livre) na tabela `chaves_protecao_dados`, para sobreviverem a reinícios; em produção, protegidas pelo Key Vault;
  - **`IUsuarioAtual`**: o usuário logado, usado pelos filtros globais do EF Core para que cada consulta só veja os dados dele;
  - **edição e feature flags** (`Edicao` e Microsoft.FeatureManagement), expostas ao app em `GET /api/config`;
  - validação das entradas;
  - **OpenAPI nativo** em `/openapi/v1.json`;
  - health checks em `/health` e `/alive`.
- **Jobs com Hangfire** (armazenados no próprio PostgreSQL):
  - sincronizar as conexões do Meu Pluggy todo dia (e também quando chegar um webhook, se houver);
  - categorizar;
  - avisar quando a autorização de uma conexão está para vencer;
  - gerar a análise mensal no dia 1.
- **.NET Aspire:** no desenvolvimento, `dotnet run --project src/PragFy.AppHost` sobe o PostgreSQL (em Docker) e a API. Também abre um painel com logs, traces e o estado de cada serviço. O banco roda num container só, com nome fixo (`pragfy-dev-postgres`), e é apagado quando o AppHost para (Ctrl+C); os dados ficam no volume `pragfy-postgres-data`. Assim não sobram containers `postgres-xxxx` de execuções anteriores.

## Banco: PostgreSQL

- **Migrations do EF Core** ficam versionadas em `src/PragFy.Infrastructure/Migrations`.
- **Dinheiro:** sempre `numeric(14,2)` (`decimal` no C#), nunca ponto flutuante.
- **Dados por usuário:** toda tabela com dados de usuário tem `usuario_id` e índice por ele, mesmo na edição Pessoal. Tabelas de catálogo, como `grupos` e `categorias`, são globais.
- **Dados sensíveis:** o texto livre do diagnóstico e os identificadores da Pluggy são criptografados na aplicação (ASP.NET Data Protection).
- **Tabelas principais:**

| Tabela | Conteúdo |
|---|---|
| `usuarios` | Conta do ASP.NET Core Identity, com nome. As tabelas auxiliares do Identity seguem o padrão `usuarios_*` e `papeis*` |
| `grupos`, `categorias` | Essencial, Dá para ajustar, Custo do dinheiro, Risco, Pagamento de dívidas; categorias de receita e despesa |
| `conexoes` | Usuário, `itemId` da Pluggy, origem (hoje, só Meu Pluggy), banco, status, última sincronização, validade da autorização |
| `contas` | Contas e cartões de cada conexão |
| `transacoes` | Descrição bruta, valor, data, categoria, `origem_categoria` (agregador, regra ou usuário), sugestão da IA (`sugestao_categoria_id`, `sugestao_porque`); sem categoria = pendente |
| `regras_categoria` | "Lembrar para as próximas": padrão da descrição → categoria |
| `dividas` | Saldo, juros ao mês, parcela, tipo (cara ou média), origem (Pluggy ou informada) |
| `diagnosticos` | Um por usuário: respostas do formulário (opções em `OpcoesDiagnostico`), estimativas de renda, custo de vida e reserva, e o texto livre criptografado (`texto_livre_protegido`) |
| `chaves_protecao_dados` | Chaves do ASP.NET Data Protection (tokens de login e texto livre) |
| `planos` | Fase, estratégia, uso do 13º, economias escolhidas |
| `leituras_ia` | Última leitura do diagnóstico pela IA, criptografada |
| `economias_sugeridas`, `analises_mensais` | Saídas da IA já validadas: economias (com a marcação "escolhida") e análises por mês |
| `uso_ia`, `lotes_analises` | Tokens de cada chamada da IA (para o custo) e os lotes da Batch API em andamento |
| `notificacoes` | Avisos ao usuário ("A classificar", análise do mês) |

## Open Finance: Meu Pluggy

**Por que não falar direto com os bancos ou com o Bacen:** no Open Finance Brasil, os bancos expõem as APIs com os dados dos clientes. Só que só pode recebê-los uma **instituição autorizada pelo Banco Central**, cadastrada no Diretório de Participantes e com os certificados e o padrão de segurança (FAPI) do Open Finance. O Banco Central regula o sistema, mas não entrega dados de clientes.

**As duas edições usam o Meu Pluggy** ([decisão 10](decisoes.md#10-meu-pluggy-o-agregador-das-duas-edições)). Quando a Comercial tiver um agregador comercial, só muda como a conexão nasce; a sincronização, as dívidas e a categorização abaixo continuam as mesmas.

**A [Pluggy](https://pluggy.ai), pelo [Meu Pluggy](https://docs.pluggy.ai/en/docs/guides/meu-pluggy-personal-use).** A Pluggy é um agregador regulado. O Meu Pluggy é o app gratuito dela para pessoas físicas conectarem os próprios bancos. Um desenvolvedor pode ler esses dados pela mesma API da Pluggy, de graça e sem due diligence, desde que sejam os **próprios dados e para uso pessoal**.

**Configuração (feita uma vez, por cada pessoa, guiada pelo assistente do app):**
1. No [meu.pluggy.ai](https://meu.pluggy.ai), entrar com o e-mail (código por e-mail, sem senha) e conectar cada banco pelo Open Finance. Cada banco é autorizado no próprio app do banco.
2. No [Dashboard da Pluggy](https://dashboard.pluggy.ai), criar a conta com o mesmo e-mail (a Pluggy exige um app autenticador) e copiar o **Client ID** e o **Client Secret** da aplicação **Demo** para o app.
3. No app, "Conectar meus bancos": a API cria um connect token (`POST /connect_token` com `clientUserId` = id da conta), e o app abre `/conectar-meu-pluggy` no navegador do celular. A página roda o Pluggy Connect só com o conector MeuPluggy (200); a pessoa entra no Meu Pluggy e autoriza. A página volta ao app por deep link (`pragfy://`, `pragfy-comercial://` ou `exp://` no Expo Go) com o `itemId`, e o app o cadastra em `POST /api/conexoes`.
   - O token e o endereço de volta vão no fragmento da URL (não chegam ao servidor nem ficam no histórico), e a página só aceita os esquemas do app.
   - Se o item novo tiver as mesmas contas de uma conexão que já existe (reautorização), a conexão troca de item em vez de duplicar os dados.

**Como a API do PragFy usa:**
- **Credenciais de cada conta** ([decisão 4](decisoes.md#4-cada-conta-com-o-próprio-meu-pluggy-e-cadastro-aberto)):
  - cada conta cola o Client ID e o Client Secret dela no app, no segundo passo do cadastro ou em Bancos conectados (`PUT /api/eu/meu-pluggy`). A API confere na Pluggy antes de guardar;
  - o secret fica criptografado (AES-256-GCM, tabela `credenciais_pluggy`), com a chave fora do banco (`CHAVE_SEGREDOS` no `.env`). O app nunca recebe o secret de volta;
  - toda chamada à Pluggy usa a credencial da conta dona da conexão, inclusive no job diário;
  - `Pluggy:ClientId` e `Pluggy:ClientSecret` do servidor (`dotnet user-secrets` no desenvolvimento, `.env` em produção, nunca no Git) valem só para a conta do dono, enquanto ela não cadastra as próprias;
  - o Client Secret vale 180 dias. Quando vence, a conta cola o novo em Bancos conectados.
- **Autenticação:** `POST /auth` troca as credenciais por uma API key que vale 2 horas. O cliente renova essa chave sozinho.
- **Conexões:** a API da Pluggy **não lista** os items de uma conta Meu Pluggy. Por isso, cada `itemId` é cadastrado no PragFy, na tabela `conexoes`: o app faz isso sozinho com o `itemId` que o widget devolve, ou a pessoa cola um Item ID. A partir daí, a API consulta o status, o banco e a validade da autorização com `GET /items/{id}`. **Cada `itemId` pertence a uma conta só, no sistema inteiro** (índice único em `conexoes.item_id`). Quem tenta cadastrar o `itemId` de outra conta recebe 409, e o banco continua só com a conta dona.
- **Sincronização:** um job diário lê `/accounts`, `/transactions`, `/bills` (faturas do cartão), `/loans` (empréstimos) e `/investments` (caixinhas e investimentos) de cada item.
  - Investimentos ativos viram registros em `investimentos`, com o valor líquido de hoje. Os resgatados por inteiro somem. Se o banco não liberar `/investments`, a sincronização segue sem eles.
  - Empréstimos e o saldo rotativo do cartão viram registros em `dividas`, com saldo e juros.
  - O ID externo de cada transação é a chave de idempotência, então nada é duplicado.
  - **Meio de pagamento e contraparte:** o `paymentData` de cada transação traz o meio (PIX, TED, DOC...) e o nome de quem pagou e de quem recebeu. O PragFy guarda o meio e o nome do outro lado (`meio_de_pagamento` e `contraparte`). Quando o banco não manda, vale a descrição.
  - **Contrato do empréstimo:** `/loans` traz a data e o valor contratado, que ficam na dívida (`data_contratacao` e `valor_contratado`) e servem para reconhecer o crédito do empréstimo. Por isso a sincronização lê os empréstimos antes das transações.
  - **Versão dos dados:** quando a sincronização passa a ler um campo novo, `SincronizadorOpenFinance.VersaoDosDados` sobe. Cada conexão guarda a versão com que foi lida, e a que está abaixo busca de novo os 12 meses da primeira carga, uma vez, para preencher o campo nas transações antigas.
- **Webhooks (opcional):** funcionam com items do Meu Pluggy (`transactions/created`, `item/updated`, `item/error`), mas exigem uma URL HTTPS pública. Entram quando a API estiver no Azure; no desenvolvimento, o job diário basta.

**Limites do Meu Pluggy:**
- **Atualização:** o Meu Pluggy sincroniza com os bancos **a cada 24 horas**, e a atualização não pode ser forçada pela API. Os dados do PragFy têm, portanto, até um dia de atraso.
  - Para não somar mais atraso, o app chama `POST /api/conexoes/sincronizar` ao abrir e ao voltar para a frente. A API busca no Meu Pluggy as conexões que não foram sincronizadas nos últimos 5 minutos.
  - O job das 7h continua, para quem não abre o app.
- **Conexões:** até **5 bancos**.
- **Autorização:** dura **1 ano**. Depois, o item passa para `LOGIN_ERROR` (`USER_AUTHORIZATION_EXPIRED`), e é preciso refazer o passo 3. O PragFy avisa antes de vencer; "Conectar meus bancos" traz o item novo, que substitui o antigo na mesma conexão.
- **Dados:** sempre reais. Para testes e desenvolvimento sem dados reais, existe o conector **Sandbox** da Pluggy. Os testes automatizados não chamam a Pluggy: simulam as respostas.
- **Produtos:** contas, transações, cartões e empréstimos aparecem no Meu Pluggy. Faturas e investimentos ainda precisam ser confirmados com dados reais no Marco 3.

**Dados abertos do Banco Central** (sem autenticação):
- **Taxas de juros por instituição e modalidade:** a API Olinda (serviço `taxaJuros` v2, `TaxasJurosDiariaPorInicioPeriodo`), no período semanal mais recente, para pessoa física.
  - **Modalidades usadas:** rotativo e parcelado do cartão, cheque especial, pessoal não consignado e consignado privado, público e INSS.
  - **O que o PragFy guarda:** a mediana de cada modalidade e a taxa de cada instituição.
  - **Onde entra:** compara os juros da dívida com o mercado e com o próprio banco (tela "Renegociar") e preenche a taxa quando o banco não informa, o que é comum no rotativo e no cheque especial.
  - **Se o Bacen não responder:** o plano usa a última referência em cache ou estimativas fixas e marca a taxa como estimada.
- **SGS (Selic, CDI, IPCA):** fica para quando a educação e a carteira precisarem desses números. Os códigos das séries ainda precisam ser confirmados.

## Regras do plano (Marco 4)

Tudo em `PragFy.Domain/Plano`, com testes; a IA (Marco 5) só explica esses números.

- **Situação do mês** (`ServicoPlano`):
  - **Com Open Finance:** o **mês típico** dos últimos 6 meses completos (ver abaixo). Com menos de 3 meses, a média simples. As transferências ficam fora.
  - **Sem Open Finance:** os números do diagnóstico.
  - **Reserva:** o saldo das poupanças **e das caixinhas e investimentos** conectados; sem eles, o valor informado.
- **Mês típico** (`AnaliseDePadroes`, em `Plano/MesTipico.cs`; [decisão 19](decisoes.md#19-plano-pelo-mês-típico)):
  - **Grupos:** as transações são agrupadas por direção e descrição normalizada. Nos Pix entre pessoas, o grupo é a pessoa, para juntar as variações do nome que o banco manda.
  - **Fixo:** o grupo aparece em pelo menos 2 de cada 3 meses (e no mínimo 3). O valor típico é a média do valor "normal" por mês. Num mês acima de 1,5× a mediana, entra a mediana, e o excesso fica **fora do padrão**. Uma conta trimestral, por exemplo, fica diluída.
  - **Variável:** os outros grupos. O típico é a média dos totais do mês, com o mesmo teto de 1,5× a mediana. O excesso também fica fora do padrão, com o nome da maior compra do mês.
  - **Renda extra:** as categorias com `Extra` (Férias, 13º salário e Saque-aniversário do FGTS) nunca entram no mês típico. O plano mostra o total e sugere o destino pela fase: dívida mais cara, reserva ou carteira.
  - **Fora do plano:** o dinheiro de empréstimo (`ForaDoPlano`) é entrada no mês real, mas não é renda e não entra no mês típico.
  - **Parcelas típicas:** os fixos de parcelas e juros viram o pagamento de dívidas do mês.
  - **Correção do usuário** (`PUT /api/transacoes/{id}/natureza`):
    - "Fixo todo mês" e "Variável" gravam uma `RegraNatureza` para o grupo.
    - "Só desta vez" marca só a transação (`SoDestaVez`), que vai para fora do padrão.
  - **No app:**
    - O Plano mostra o mês normal pelos mesmos destinos do mês real, com "Como o PragFy chegou nesses números" recolhido.
    - O Início mostra as contas fixas que ainda vêm no mês.
    - A correção de cada transação fica recolhida em "No plano, conta como…".

## Para onde vai o dinheiro (destinos), saldo e dívidas

O app responde 4 perguntas, sempre com as mesmas palavras ([decisão 13](decisoes.md#13-o-mês-pelos-destinos-do-dinheiro)): quanto tem na conta, quanto entrou, quanto saiu (e com o quê), quanto foi investido, quanto deve e o que fazer agora.

- **Destinos** (`Categorias/Destinos.cs`):
  - **Contas da vida:** o grupo Essencial, fora o que foi pago no débito.
  - **Serviços:** serviços online conhecidos, em Delivery (iFood, 99 Food, Uber Eats...), Transporte por app (Uber, 99, inDrive), Streaming, Apps e jogos e Compras online ([decisão 14](decisoes.md#14-o-destino-de-cada-transação)).
  - **Transações:** todo Pix e toda TED que sai, para pessoas e empresas (menos para um serviço online conhecido, que fica em Serviços), em "Transações (PIX)" e "Transações (TED)" ([decisão 14](decisoes.md#14-o-destino-de-cada-transação)). Também a compra no débito das categorias de Contas da vida e de Outros, como "Débito · categoria" ([decisão 12](decisoes.md#12-regime-de-caixa)).
  - **Outros:** o antigo Escolhas, com Dá para ajustar e Risco (restaurantes e lanches, lazer, roupas, outros gastos, apostas), quando não foi pago no débito. O que ainda está a classificar também entra aqui. Vai ser dividido em destinos mais claros aos poucos.
  - **Dívidas:** o pagamento da fatura do cartão, parcelas, juros e tarifas.
  - **Investido:** caixinha e investimentos, menos o que voltou. Não é gasto: fica fora do "Saiu".
  - **Ficou na conta:** o resto. O mês real não mostra; no plano, é a sobra do mês normal.
- **O mês real mostra três linhas,** como numa planilha, e cada uma abre no detalhe:
  - **Entrou:** de onde veio, por categoria. O dinheiro de empréstimo é uma entrada como as outras, na categoria "Empréstimo"; o saldo dele aparece em Dívidas.
  - **Saiu:** contas da vida, serviços, transações, outros e dívidas, que abrem nas categorias.
  - **Investido:** quanto aplicou e quanto resgatou (`Aplicado` e `Resgatado` no extrato).

  **Regime de caixa:** conta o que saiu da conta. A compra no cartão não entra no mês; entra o pagamento da fatura, em Dívidas. Transferências entre contas e a caixinha ficam de fora. A regra está num ponto só, `Destinos.DaTransacao` (nulo = não conta no Saiu), e `CalculoResumoMensal.ContaNoMes`.
- **Cálculo:**
  - `CalculoResumoMensal` faz o mês real.
  - `PerfilDoMes.Destinos` faz o mês normal: os fixos de cada categoria, mais o variável típico repartido pelo peso de cada categoria.
  - O app mostra os dois com a mesma barra (`componentes/dinheiro.tsx`), e as cores ficam em `DESTINOS` (`tema/cores.ts`).
- **Saldo e dívidas** (`CalculoPatrimonio`, `GET /api/patrimonio`):
  - **Na conta:** as contas correntes.
  - **Investido:** caixinha, poupança e investimentos. A API separa o guardado (poupança e renda fixa bancária: caixinha, CDB, LCI, LCA), que é a reserva do plano, do resto (Tesouro, fundos, ações, previdência). O app mostra a soma.
  - **Dívidas:** cada empréstimo ou financiamento (saldo, parcelas e juros) e o limite usado do cartão. O rotativo fica de fora, porque já está no limite usado.
  - **Limite usado do cartão:** é o saldo que o banco informa, e inclui as parcelas que ainda vão cair nas próximas faturas. A API separa a **fatura atual** das **parcelas futuras** (as transações do cartão com data depois de hoje).
- **Detalhe do empréstimo** (`CalculoEmprestimo`, `GET /api/dividas/{id}`): tocar no empréstimo, no card Dívidas do Início, abre as parcelas.
  - **Parcelas:** quantas faltam e de quanto, o total do contrato e as já pagas (`installments` da Pluggy, quando o banco manda), o que falta pagar (restantes × parcela) e o mês da última.
  - **Contrato:** data, valor contratado e juros.
  - **Parcelas pagas no extrato:** os débitos de "Parcelas de dívidas" com o valor da parcela (até 2% de diferença), depois da data do contrato. Se outra dívida tem parcela parecida, a tela avisa que a lista pode misturar as duas.
- **Fatura do cartão** (`CalculoFatura`, `GET /api/cartao/fatura`): tocar no limite usado abre a fatura aberta de cada cartão.
  - **Ciclo:** o fechamento vem da Pluggy (`creditData.balanceCloseDate` e `balanceDueDate`). Sem ele, a sincronização estima pelas faturas fechadas: fecha 7 dias antes do último vencimento, e a tela diz que é aproximado. Sem nada disso, usa os últimos 30 dias.
  - **O dia do fechamento já é da fatura seguinte.** O Nubank lança a parcela do mês nesse dia, então o ciclo vai do fechamento anterior até a véspera do próximo.
  - **Fixos e compras:** fixo é o que o mês típico marca como fixo ou é Streaming, e nunca uma parcela (a parcela se repete todo mês, mas é compra). O resto é compra, do maior para o menor. O estorno desconta. O pagamento da fatura fica de fora.
  - **Parcelas de uma compra:** lidas do "n/N" no fim da descrição (`Parcelamento`) e juntadas pela descrição sem a parcela, pelo total e pelo valor. Cada uma é paga, desta fatura ou próxima. As que o banco não mandou ganham a data estimada, mês a mês.
  - **Outros lançamentos:** a diferença entre a fatura atual do banco e a soma do ciclo (fatura anterior em aberto, juros, lançamento que ainda não chegou), para a conta fechar.
  - **Fatura fechada e ainda não paga** (`Fechada`): entre o fechamento e o vencimento, sem o "Pagamento recebido" no cartão, a fatura atual é a que fechou, porque é o valor que o banco cobra. O que já caiu no ciclo seguinte aparece à parte (`NaProximaFatura`).
  - **Compras por categoria** (`ComprasPorCategoria`): as compras vêm agrupadas pela categoria, com o nome do serviço. Na parcelada, "Trocar categoria" abre a transação.
  - **Fatura paga** (`CalculoFatura.MontarPaga`, `GET /api/cartao/fatura/paga/{transacaoId}`): tocar no pagamento da fatura (no extrato) abre o ciclo que fechou antes dele, com o valor pago como total. Sem data de fechamento, usa 7 dias antes do pagamento. Com mais de um cartão, fica o que fecha melhor com o valor pago.
- **Telas:**
  - **Início:** o saldo na conta; o mês (com setas para trocar) em Entrou, Saiu e Investido; as dívidas (cada uma abre o detalhe do empréstimo ou a fatura); e a fase do plano.
  - **Mês fechado** (Início, embaixo das dívidas): o último mês que fechou (no dia 1º de dezembro, novembro) em quatro torres, Receitas, Despesas, Investimentos e Dívidas. O tracinho em cada torre marca o mês anterior, e a legenda diz o valor e quanto mudou (verde quando a mudança é boa, vermelho quando é ruim). Toca para abrir a Evolução da conta.
  - **Evolução da conta** (`CalculoEvolucao`, `GET /api/evolucao?meses=24`): os meses fechados, a partir do primeiro com transações, pelas mesmas contas do resumo do mês.
    - **Séries:** Receitas é o que entrou; Despesas, os destinos de gasto fora Dívidas; Dívidas, o que foi pago no mês de fatura, parcelas, juros e tarifas (não o saldo devedor, que o Open Finance não dá mês a mês); Investimentos, o que foi para a caixinha e os investimentos menos o que voltou.
    - **Curva:** período de 3, 6 ou 12 meses ou tudo, e as séries escolhidas por chips. Tocar num mês mostra os valores dele e a diferença para o mês anterior. O eixo começa no zero e vai até um número redondo com folga em cima (passos de 1, 2, 2,5 ou 5 vezes 10ⁿ), para a linha mais alta não colar no topo e as subidas e quedas ficarem na proporção real. Cada mês tem uma largura mínima: quando não cabem todos, a curva rola para o lado e abre no mês mais recente.
    - **Comparar meses:** dois meses, lado a lado, sempre o de antes à esquerda e o de depois à direita (as setas não deixam um passar do outro), com a diferença de cada série.
    - **Por categoria:** gastos ou receitas dos dois meses, das maiores mudanças para as menores.
    - Os gráficos são feitos só com `View` (sem `react-native-svg`), para chegar ao APK pelo EAS Update.
  - **Extrato:** o mês em seções por categoria (entradas primeiro, depois PIX, TED e o débito por categoria, os gastos e, no fim, em cinza, as compras no cartão, "No cartão · vai para a fatura", e o que não conta como gasto). O filtro tem duas camadas, que se combinam:
    - **sentido:** um seletor com Tudo, Entradas e Saídas. Tudo mostra os dois sentidos.
    - **categorias:** Contas da vida, Serviços, Transações, Outros, Dívidas e Investido, numa linha que rola para o lado, cada uma com a cor do destino. Dá para marcar várias, e sem nenhuma marcada vale todas.
    - **Visual das seções:** cada seção tem o título e o total em cima e as transações num cartão só, separadas por um fio, como as listas da aba Conta.
    - **Total filtrado:** embaixo dos filtros, o quanto entrou e saiu no que está filtrado, sem o que só mudou de lugar e sem o cartão.
    - **Agrupamento:** nas seções que não são Pix nem TED (Serviços, Contas da vida, o débito por categoria, o cartão, as entradas), as transações com o mesmo nome no mesmo sentido viram uma linha com a soma e a quantidade, que abre em cada uma: "iFood · 18 pedidos", "Bistek · 2 compras". O grupo é o serviço reconhecido ou, sem ele, o nome na tela sem caixa, acentos e números. Com uma só, fica a linha de sempre. "A classificar" não agrupa aqui, porque a tela de classificação já agrupa. Em "Transações (PIX)" e "Transações (TED)", as transações com a mesma contraparte viram uma linha por sentido (o que mandou e o que recebeu), com a soma e a quantidade; tocar abre cada uma. A contraparte é agrupada pela chave normalizada do nome (`ChaveContraparte`), e os Pix sem nome ficam juntos em "Sem nome".
  - **Plano:** a fase e o mês normal.
- **Fase** (`DeterminacaoFase`):
  - **1 · Sair do vermelho:** dívida cara (rotativo, cheque especial ou juros a partir de 4% ao mês), contas atrasadas ou mês no negativo.
  - **2 · Criar um colchão:** reserva menor que 3 meses de gastos.
  - **3 · Fazer o dinheiro crescer:** os demais.
- **Plano de dívidas** (`SimulacaoDividas`):
  - **Simulação mês a mês:** os juros entram no começo do mês; depois o pagamento cobre as parcelas mínimas, e o resto vai para a dívida da vez.
  - **Estratégia:** maior juros primeiro ou menor dívida primeiro.
  - **Extra no 1º mês:** opcional, como a 1ª parcela do 13º.
  - **Pagamento mensal:** sugerido como renda menos custo de vida; o usuário pode mudar.
  - **"Só o mínimo":** mostra quanto o rotativo cresce sem o plano, respeitando o teto legal de 100% (Lei 14.690/2023).
- **Renegociar** (`Renegociacao`): compara a taxa com a mediana do mercado e com a do banco do usuário. Sugere alternativas mais baratas (parcelar a fatura, empréstimo pessoal e, para CLT ou servidor, consignado), em 18 parcelas pela tabela Price, e monta uma mensagem pronta pedindo o CET.
- **Reserva** (`CalculoReserva`): metas de R$ 500, 1 mês de gastos e a reserva completa (3 meses, ou 6 com renda variável), com prazo calculado pela sobra.
- **Carteira** (`CalculoCarteira`):
  - **Perfil:** vem da reação a uma queda de 20%, com as proporções do protótipo.
  - **Objetivo de médio prazo:** +5 pontos para a renda fixa.
  - **Reserva incompleta:** metade da sobra vai para ela até completar.
  - **Produtos:** nenhum é indicado; o PragFy mostra só a proporção por classe.

## Categorização

Toda transação passa pelas etapas abaixo, em ordem, até ter uma categoria (`Categorizador`, no domínio):

O objetivo é classificar sozinho tudo o que dá e deixar para o usuário só o que ninguém além dele sabe, como um Pix sem o nome de quem recebeu.

1. **Regras do usuário**, criadas com "lembrar para as próximas". Vêm primeiro porque o usuário sabe mais que o banco. A chave é a descrição normalizada (sem números, acentos e caixa): "PIX RECEBIDO J SILVA 21/11" e "Pix recebido J Silva 05/12" casam com a mesma regra.
2. **Operações do banco, pela descrição** (`RegrasDescricao.Operacao`). Exemplos: "Pagamento de fatura", "Aplicação RDB" e "Resgate RDB", "IOF de compra internacional", "Reembolso recebido pelo Pix", "Valor adicionado na conta por cartão de crédito" (Pix no crédito). Vêm antes da Pluggy, que costuma classificar essas operações como "Transfers".
   - **Pagamento da fatura de qualquer banco:** a lista junta "pagamento", "pagto", "pgto", "pag", "pg" e o débito automático com "fatura", "fat" e "cartão de crédito". Ela reconhece "PAGTO CARTAO CREDITO", "PAG FAT CARTAO", "DEB AUTOM FATURA" e "Pagamento fatura Inter", por exemplo. "Cartão" sozinho não basta, porque "pagto cartão débito" é compra.
   - **No cartão, todo crédito com "pagamento" é o pagamento da fatura** ("Pagamento recebido", "PGTO DEBITO CONTA"). Assim ele não desconta da fatura como se fosse estorno.
3. **Categoria da Pluggy** (`MapeamentoCategoriaAgregador.Mapear`), pelo nome, com plural tolerado ("Investments" casa com "investment"). Inclui "Same person transfer", "Transfer - Internal", "Tax on financial operations", "Airport and airlines" e "Healthcare".
4. **Crédito do empréstimo** (`ContratoDeEmprestimo`). Uma entrada que cai até 3 dias antes ou depois da data de um contrato de empréstimo, com valor entre 90% e 100% do contratado (o IOF sai do valor), vira "Empréstimo".
   - Antes do Pix, a Pluggy diz o que é entre contas próprias ("Same person transfer") ou fatura, e isso vale para a saída: um Pix para a própria conta em outro banco continua "Entre suas contas".
   - **A entrada de outra conta sua só é "Entre suas contas" com o par:** a saída no mesmo valor, em até 3 dias, em outra conta conectada (`SaidaEntreContas`). Sem o par, o dinheiro veio de fora do PragFy (o salário que cai num banco não conectado e é repassado, por exemplo) e conta como entrada, pelo meio ("Transações (PIX)"). A sincronização refaz essa conta a cada vez, então conectar o outro banco depois tira a entrada do mês.
   - Uma entrada que a Pluggy já reconhece como receita (salário, benefícios) continua essa receita, mesmo que tenha vindo por Pix.
5. **Serviços online conhecidos, pela descrição** (`Categorias/Servicos.cs`), só para gastos. Cada serviço tem um nome ("iFood", "Prime Video", "Mercado Livre") e uma subcategoria de Serviços. Vem antes do Pix, porque serviço é serviço qualquer que seja o meio (um Pix para a Uber é corrida), e antes da categoria da Pluggy, porque o nome é mais preciso: "Amazon Music" chega como "Digital services". O iFood Pago, banco por onde restaurantes recebem, não conta como o app. A ordem dos termos importa ("uber eats" antes de "uber", "amazon music" antes de "amazon"), e a 99 é reconhecida na descrição original ("99Food", "99APP"), porque a chave perde os números. O nome do serviço vai na resposta do extrato (`servico`).
6. **PIX e TED** (`TransferenciaEntrePessoas`). Todo outro Pix vira "Transações (PIX)" e toda TED, DOC ou TEF vira "Transações (TED)", nos dois sentidos e para pessoas ou empresas.
   - O meio vem do banco (`paymentData`); sem ele, da descrição. "Transferência enviada/recebida" sem dizer o meio conta como Pix, o mais comum, e dá para trocar na transação.
   - A contraparte vem do banco ou do que vem depois do "|" ou do prefixo, sem os números do MEI no começo. Vale também para o formato de outros bancos ("PIX RECEBIDO FULANO DE TAL 21/11").
   - Se o Pix para a mesma pessoa for, por exemplo, o aluguel, o usuário troca a categoria com "lembrar", e a regra dele vale mais.
7. **Estabelecimentos conhecidos, pela descrição** (`RegrasDescricao.Estabelecimento`), só para gastos: bares, restaurantes e padarias (em "Restaurantes e lanches"), farmácias e óticas, postos, LATAM, cinemas...
8. **Compra genérica da Pluggy** (`MapearGenerica`). Um gasto que a Pluggy reconheceu como compra mas não detalhou ("Shopping", "Services", "Houseware") vira "Outros gastos", e o usuário troca se quiser. Uma entrada "Shopping" vira "Outras entradas" (estorno). O que a Pluggy chama de transferência e não foi reconhecido ("Crédito em conta" sem contrato) continua pendente.
9. **Sobrou sem categoria:**
   - a transação fica pendente (`categoria_id` nulo) e aparece em "A classificar", **agrupada pela descrição**: um cartão por pessoa ou estabelecimento, com a quantidade e o total. Uma escolha com "lembrar" cria a regra e classifica o grupo todo;
   - o usuário recebe um aviso, por exemplo: "3 transações para classificar", no app e por push;
   - com a IA ligada, ela sugere a categoria e o porquê (depois de cada sincronização e ao abrir "A classificar"); o usuário confirma com "Sim, é X" ou escolhe outra.

**Na tela, só o nome.** A descrição mostrada (`DescricaoParaExibir`, `NomeDaTransacao`) tira o prefixo da operação que o banco põe antes do nome: "Compra no débito|VIELA BAR" vira "VIELA BAR", "Transferência enviada pelo Pix|FULANO" vira "Fulano", e o mesmo para "Compra no débito via NuPay", "Pagamento efetuado", "Parcela Paga", "Reembolso recebido pelo Pix" e os formatos com " - " ou sem separador ("COMPRA CARTAO DEBITO ..."). O meio já aparece na seção e no ícone. A descrição completa continua guardada e é a que vale para as regras e a categorização.

Termos sempre casam inteiros: "bar" não casa com "barateiro" e "gas" não casa com "gasolina". As regras automáticas gravam a origem `Agregador`, e a categoria original da Pluggy fica em cada transação, para ajustar as listas com dados reais.

**O histórico acompanha as regras.** Cada sincronização busca no banco só a janela recente (12 meses na primeira, 10 dias nas seguintes), mas reaplica as regras em todas as transações do usuário que não foram escolhidas à mão. Assim, uma versão nova das regras ou uma regra nova do usuário corrige também os meses antigos.

**Transferências não são receita nem despesa.** Pagamento da fatura, transferência entre contas próprias e "Investimentos e caixinhas" (aplicação e resgate, como a caixinha do Nubank, que chega como "Aplicação RDB") têm categorias próprias (`TipoMovimento.Transferencia`). Entre contas e caixinha ficam fora do resumo do mês, senão guardar dinheiro pareceria gasto. No extrato, aparecem em cinza, sem sinal, com "entre suas contas", e o filtro Entradas não as mostra.

**O cartão conta pela fatura.** A compra no cartão de crédito tem categoria (para a fatura e as sugestões de economia), mas não entra no Saiu: o que entra é o pagamento da fatura, em Dívidas, no dia em que sai da conta. Assim nada conta duas vezes ([decisão 12](decisoes.md#12-regime-de-caixa)).

**O meio decide o destino do débito.** "Compra no débito" (pela descrição, porque o Nubank manda `paymentMethod` "OTHER") ganha o meio `DEBITO`. A categoria vem do nome do estabelecimento, como sempre; se ela é de Contas da vida ou de Outros, o destino vira Transações (Serviços fica em Serviços). Na troca de categoria, essas seções aparecem como "Transações · Débito · contas da vida" e "Transações · Débito · outros".

**Categorias do usuário.** O "+" no fim de cada seção da troca de categoria cria uma categoria com nome, ícone e cor (`CategoriaDoUsuario`, `POST/PUT/DELETE /api/categorias`), só para aquele usuário. O id carrega o grupo (`u.ajustavel.k3f9q2`), então o domínio sabe o tipo e o destino sem consultar o banco. Ao apagar, as regras dela somem e as transações voltam para a classificação automática. Por isso as categorias não têm FK para `categorias`: a API valida que o id existe no catálogo ou é do usuário.

**Empréstimo: o dinheiro entra, a parcela sai.** O crédito de um empréstimo é reconhecido pelo contrato (etapa 4), pela categoria da Pluggy ("Loans and financing" numa entrada) ou pela descrição ("Liberação de empréstimo", "Crédito pessoal liberado"). Ele vai para "Empréstimo", uma receita que conta no Entrou do mês, mas fica fora do mês típico do plano (`ForaDoPlano`). Cada parcela paga ("Parcela Paga | ...") vai para "Parcelas de dívidas" e conta como saída no mês em que sai. O saldo devedor e as parcelas restantes aparecem em Dívidas e no Plano. Assim, o que o usuário faz com o dinheiro (um Pix para alguém, por exemplo) é só mais uma saída, sem precisar ligá-la ao empréstimo.

**Parcelas futuras ficam fora até o dia.** O banco já lista as próximas parcelas de uma compra no cartão, com a data de cada mês (`Mercadolivre*Mercadol 6/10` em 16/12). Elas aparecem no extrato em "Próximas parcelas" (`prevista: true`, total em `saidasPrevistas`), mas só entram no Entrou/Saiu quando chegar a data, no fuso de Brasília.

**Resultado não é saldo.** O resultado do mês é o que entrou menos o que saiu. O saldo da conta e a fatura do cartão vêm de `/api/contas`, e o total na caixinha vem de `/api/investimentos`. Eles aparecem separados, no Início e em Gastos. O extrato também traz `guardado`: o que foi para a caixinha no mês menos o que foi resgatado. Assim dá para fechar a conta: saldo = o que havia + resultado − guardado.

**Toda categoria pode ser trocada.** No extrato, tocar numa transação classificada abre a troca de categoria (`GET /api/transacoes/{id}`, que também diz quantas outras têm a mesma descrição). Com "lembrar", a troca vale para as iguais e para as próximas. Exemplo: um Pix do próprio nome vindo de um banco que não está conectado já conta como entrada ("Transações (PIX)"); se for o salário, o usuário troca para Salário uma vez, com "lembrar", e todos os meses passam a contar como salário.

Ao classificar, a categoria precisa combinar com o sentido: entrada só pode ser receita ou transferência, e saída só pode ser despesa ou transferência. A escolha do usuário nunca é sobrescrita por uma nova sincronização, nem pela reaplicação no histórico.

A IA só sugere. A categoria final é sempre do usuário ou de uma regra que ele mesmo criou.

## IA: Claude API

- **Integração:** SDK oficial em C# (NuGet `Anthropic`), no `PragFy.Infrastructure`.
- **Modelo:** `claude-opus-5-5` (US$ 4 por milhão de tokens de entrada e US$ 20 por milhão de saída). A profundidade de cada tarefa é ajustada com `effort`.

| Tarefa | Effort | Formato | Rota |
|---|---|---|---|
| Sugerir categoria das pendentes | `low` | JSON com schema: categoria e porquê (até 40 por vez) | `POST /api/transacoes/pendentes/sugerir` |
| Leitura do diagnóstico e do texto livre | `high` | JSON com schema: título, resumo, pontos de atenção, o que está bom, primeiro passo | `GET/POST /api/ia/leitura` |
| Sugestões de economia | `medium` | JSON com schema: categoria, título, detalhe, economia por mês, dificuldade | `GET/POST /api/ia/economias`, `PUT /api/ia/economias/{id}` |
| Análise mensal | `medium` | JSON com schema, pela **Batch API** (50% mais barata) | `GET /api/analises`, `POST /api/analises/gerar` |
| Pergunte à IA | `medium` | Texto, com o contexto opcional (`sobre`) do plano ou da dívida | `POST /api/ia/perguntar` |

O código fica em `PragFy.Infrastructure/IA` (`AssistenteClaude`, `LoteDeAnalisesClaude`, `Prompts`, `ServicoIA`), atrás das interfaces `IAssistenteIA` e `ILoteDeAnalises` do domínio. Os testes usam uma IA falsa que devolve de propósito propostas inválidas, para provar que a validação as barra.

**Regras de uso da IA:**
- **Prompt de sistema fixo, com cache (prompt caching).** Ele traz as regras do PragFy (não indicar produtos, não inventar números, tom sem julgamento, apostas com CAPS e autoexclusão, linguagem simples, essencial não se corta) e a lista de categorias. O que muda por usuário vem na mensagem, depois do trecho em cache.
- **A IA propõe, o código confere (`ValidacaoIA`).**
  - Economias:
    - só em despesas reais, não essenciais e que não sejam dívida;
    - o valor nunca passa do gasto;
    - uma por categoria;
    - no máximo 8.
  - Categorias: só valem as do catálogo e que combinam com o sentido (entrada ou saída).
  - Números de documento ou conta que aparecem nos textos viram "•••".
- **As economias escolhidas entram no plano:** `SituacaoFinanceira.EconomiasEscolhidas` soma na capacidade de pagar dívidas (fase 1) e no quanto guardar (fases 2 e 3).
- **Análise mensal:** dois jobs do Hangfire. Dia 1 às 8h, um cria o lote com um pedido por usuário que tem diagnóstico. A cada hora, no minuto 15, outro coleta o lote quando ele termina, salva a análise e avisa no app. Os jobs só são registrados quando a chave da API existe.
- **Recusas e falhas:**
  - `fallbacks: "default"` (beta `server-side-fallback-2026-07-01`);
  - `stop_reason = refusal` vira 422;
  - sem chave ou com chave inválida, a API responde 503 e o app mostra como ligar a IA.
- **LGPD:** a IA recebe o mínimo necessário. Nada de CPF, nome, número de conta ou e-mail. A leitura salva e o texto livre ficam criptografados (Data Protection).
- **Custo:** cada chamada grava os tokens em `uso_ia`, e `GET /api/ia/uso` mostra o custo estimado do mês. Se a categorização em volume pesar, ela pode passar para o `claude-haiku-5-5`, depois de medir.

## Preferências do usuário

Duas funções são escolha de cada usuário, nas configurações do app: a **IA** e as **notificações no celular**. As duas ficam em `usuarios` (`ia_ativada` e `notificacoes_ativadas`, padrão `true`). O app lê em `GET /api/eu` (`preferencias`) e muda em `PUT /api/eu/preferencias`, que só altera os campos enviados.

A edição decide o que **existe**: a IA só existe se o servidor tiver a chave (`iaConfigurada` em `GET /api/config`). O usuário decide o que **usa**. A API também respeita as preferências, não só o app:

- **IA desligada:**
  - toda ação do `ServicoIA` que chama a Claude lança `IaDesligadaException`, e as rotas da IA respondem **403** com "A IA está desligada nas suas configurações.";
  - os caminhos automáticos conferem `ServicoIA.LigadaAsync` (chave no servidor **e** preferência ligada): a sugestão de categorias depois de sincronizar, na rota e no job diário, e o lote da análise mensal, que só inclui quem tem a IA ligada;
  - o que a IA já gerou (leitura, economias, análises) continua guardado e visível. O app esconde as funções de IA.
- **Notificações desligadas:** o `EnvioDePushJob` não manda push para o usuário, mas marca os avisos como enviados. O aviso continua no app, e religar não dispara os avisos acumulados.

No app, tudo fica na aba **Conta**. O hook `useIA()` (`apps/mobile/src/api/consultas.ts`) junta as duas condições (`disponivel` = chave no servidor, `ativada` = preferência) e as telas só mostram o que é de IA quando `ligada`. O **tema** (Sistema, Claro ou Escuro) é do aparelho, não da conta: fica no armazenamento local (`useTema` em `apps/mobile/src/tema/cores.ts`).

## Infra e operação

**Edição Pessoal** ([decisão 2](decisoes.md#2-edição-pessoal-no-pc-do-dono)), custo zero:

```
 Celular (APK)  ──HTTPS──►  Tailscale (rede privada, *.ts.net)
                                │ tailscale serve → 127.0.0.1:5090
                                ▼
 PC do dono · Docker Compose (deploy/pessoal)
   api      (imagem de src/PragFy.Api/Dockerfile, migrations na inicialização, Hangfire)
   postgres (volume pragfy_dados; backup.ps1 → pg_dump)
   painel   (painel do Aspire em 127.0.0.1:18888: logs, traces e métricas)
```

- **Rede:** nenhuma porta fica aberta para a internet. O celular e o PC estão na mesma rede do Tailscale, que dá o HTTPS.
- **Segredos:** no `deploy/pessoal/.env`, fora do Git, criado pelo `configurar.ps1` (senha do banco e token de configuração aleatórios). No desenvolvimento, continuam no `dotnet user-secrets`.
- **Primeira conta:** fora do desenvolvimento, o app pede o token de configuração inicial (`X-Token-Configuracao`). `GET /api/config` avisa quando ele é necessário (`precisaTokenConfiguracao`).
- **Push:**
  - O app registra o token do Expo em `PUT /api/dispositivos` e o remove ao sair.
  - O `EnvioDePushJob` roda a cada minuto: cada aviso novo (não lido e com menos de 24 horas) vai uma vez para os celulares do usuário, pelo serviço do Expo, que entrega pelo FCM.
  - Tokens recusados (app desinstalado) são apagados.
  - Se o serviço estiver fora do ar, o envio é tentado de novo no minuto seguinte.
- **Monitoramento:** o painel do Aspire recebe a telemetria por OpenTelemetry, e o `/health` alimenta o healthcheck do Compose. Os problemas nas conexões com os bancos (Meu Pluggy) viram aviso e push.
- **Backup:** `backup.ps1` (todo dia, pelo Agendador de Tarefas do Windows) e `restaurar.ps1`.

**Edição Comercial** ([decisão 3](decisoes.md#3-edição-comercial-no-azure-brazil-south-sem-custo)):
- Azure for Students, região Brazil South: Container Apps com escala até zero (a mesma imagem) e PostgreSQL Flexible Server B1MS, sem custo (`deploy/comercial`);
- webhooks do agregador, quando houver um, disparando a sincronização; o job diário fica como rede de segurança;
- Key Vault e Application Insights quando houver receita.

**Nas duas edições:**
- **Segredos nunca entram no Git.**
- **CI com GitHub Actions:**
  - build e testes do .NET;
  - build da imagem Docker da API;
  - checagem de tipos e lint do app, a cada PR.
- **Proteção dos dados:** mesmo na edição Pessoal, são dados financeiros reais.
  - Login obrigatório e HTTPS.
  - Logs sem dados pessoais.
  - Apagar a conta e todos os dados pelo app.
  - A parte formal da LGPD (termos, política de privacidade, consentimentos registrados, encarregado de dados) entra na edição Comercial.

## Como rodar no desenvolvimento

Pré-requisitos: .NET 10 SDK, Node.js LTS e Docker Desktop aberto.

```bash
dotnet run --project src/PragFy.AppHost     # sobe PostgreSQL + API e abre o painel do Aspire
cd apps/mobile && npm install && npx expo start   # app: "w" abre no navegador; o Expo Go abre no celular
dotnet test                                  # testes
```

## Marcos

1. **Fundação:** repositório, solution .NET com Aspire e PostgreSQL, primeira migration, app Expo com Expo Router e CI.
2. **Contas e onboarding:**
   - configuração da edição (`Edicao`, feature flags e `GET /api/config`);
   - login com Identity (cadastro aberto desligado na Pessoal e conta do dono criada na tela de primeiro acesso);
   - `IUsuarioAtual` com filtros por usuário;
   - onboarding e diagnóstico (formulário e texto livre).
   
   As estimativas de renda, custo de vida e reserva dão lugar aos dados do Open Finance no Marco 3.
3. **Open Finance:** cliente da Pluggy com as credenciais do Meu Pluggy → cadastro dos `itemId` → sincronização (no cadastro, pelo botão e todo dia às 7h no Hangfire e ao abrir o app) → contas, transações, dívidas → categorização → "A classificar" com aviso no app.
   - **Falta confirmar com dados reais:**
     - quais produtos o Meu Pluggy entrega (faturas, empréstimos);
     - os nomes das categorias da Pluggy no mapeamento;
     - se o saldo do cartão é o melhor valor para o rotativo.
4. **Regras do domínio:** fases, plano de dívidas com simulação e preferências, Renegociar (com os juros do Bacen pela API Olinda), reserva em metas e carteira por proporção. As economias sugeridas, que aumentam o valor a pagar ou a guardar, chegam com a IA no Marco 5.
5. **IA:** leitura do diagnóstico (abre ao salvar o diagnóstico), sugestão de categoria em "A classificar", economias que entram no plano, análise mensal pela Batch API e "Pergunte à IA" (com atalhos no plano e no Renegociar).
   - **Falta confirmar com a chave real:** a qualidade das respostas em português e o custo por mês com os dados reais.
6. **Produção da edição Pessoal** ([decisão 2](decisoes.md#2-edição-pessoal-no-pc-do-dono)):
   - imagem Docker da API e Docker Compose no PC, com painel do Aspire, backup e restauração;
   - acesso pelo Tailscale;
   - token de configuração inicial no app;
   - push pelo Expo e FCM;
   - apagar a conta;
   - APK de Android pelo EAS.

   Os webhooks ficaram para a Comercial, porque precisam de um endereço público.
   - **Falta testar no celular de verdade:** o push e o APK. Dependem das contas do Expo e do Firebase.
7. **Visual do protótipo e configurações:**
   - barra de abas (Início, Gastos, Plano, Conta) no grupo `src/app/(abas)`; as outras telas abrem por cima, no `Stack`;
   - fonte Inter (`@expo-google-fonts/inter`, com `fonte(peso)` em `tema/tipografia.ts`), ícones Ionicons (`componentes/icone.tsx`, com o mapa dos ícones de categoria) e degradês pelo `backgroundImage` nativo do React Native;
   - blocos do protótipo em `componentes/blocos.tsx`: cartão de destaque, item com ícone e seta, indicador de fase (com o porquê da fase no Plano), saudação com o sino, aviso pendente e cabeçalho com voltar;
   - **listas agrupadas** iguais em todo o app: `Grupo` (`componentes/ui.tsx`, título e total em cima, linhas num cartão só separadas por um fio) com `LinhaDeLista` (`componentes/blocos.tsx`, ícone, título, texto e valor ou seta). Usadas no Extrato, nas dívidas e na IA do Início, na ordem de pagamento e nos 3 passos do Plano, na aba Conta e no Como renegociar;
   - superfícies planas: no tema escuro os cartões não têm sombra (só a borda fina), e o botão principal não tem brilho;
   - aba Conta com perfil, IA, notificações e tema ([Preferências do usuário](#preferências-do-usuário));
   - tudo em JavaScript: chega ao APK instalado pelo `npm run publicar` (EAS Update), sem build novo.

**Depois, a edição Comercial:**
- escolher o agregador, com o provider e o widget no app;
- cadastro aberto, com confirmação de e-mail;
- a parte formal da LGPD;
- cobrança;
- Key Vault e Application Insights no Azure;
- exportar os dados pelo app;
- publicação nas lojas.

Tudo isso por cima da mesma base.
