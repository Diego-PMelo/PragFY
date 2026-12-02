# Arquitetura do PragFy

O PragFy conecta as contas do usuário pelo Open Finance, entende a situação real dele com IA e monta o plano da fase em que ele está:

1. sair do vermelho;
2. criar um colchão;
3. investir.

Este documento descreve como o app real é construído. As decisões e os motivos de cada uma estão em [`decisoes/`](decisoes/).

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
   │  jobs em segundo plano (Hangfire): sincronizar, categorizar, análise mensal
   ├──► Pluggy (Open Finance) ◄── webhooks
   ├──► Claude API (IA)
   ├──► APIs abertas do Banco Central (SGS, taxas de juros)
   └──► Expo Push (notificações)
```

É um **monolito modular**: um deploy só, com os módulos separados por pasta e por projeto. Para um time pequeno, isso é mais rápido de desenvolver e mais barato de operar do que microsserviços. Um módulo só vira serviço separado se um dia houver motivo medido para isso.

## Repositório

```
apps/mobile/                 App Expo (Android, iOS e web)
src/PragFy.Api/              Endpoints HTTP, autenticação, OpenAPI
src/PragFy.Domain/           Regras puras, sem banco nem rede
src/PragFy.Infrastructure/   EF Core + PostgreSQL e clientes externos (Pluggy, Claude, Bacen)
src/PragFy.AppHost/          .NET Aspire: sobe tudo no desenvolvimento
src/PragFy.ServiceDefaults/  Telemetria, health checks e resiliência compartilhados
tests/                       Testes do domínio e da API
prototipo/                   Protótipo navegável usado na fase de prototipação
docs/                        Este documento e as decisões
```

## Front: React Native + Expo (TypeScript)

O mesmo código gera o app Android, o iOS e a versão web.

| Peça | Para quê |
|---|---|
| **Expo Router** | Rotas por arquivo em `apps/mobile/app/`. Cada tela do protótipo vira uma rota. |
| **TanStack Query** | Chamadas à API, cache e atualização dos dados. |
| **Cliente gerado do OpenAPI** | Os tipos do front saem do OpenAPI da API, então front e back nunca divergem. |
| **React Hook Form + Zod** | Formulários do diagnóstico. |
| **Zustand** | Estado local pequeno: sessão e preferências. |
| **NativeWind** | Estilos com classes no estilo Tailwind. As cores vêm do protótipo. |
| **react-native-gifted-charts** | Gráficos: simulação das dívidas e gastos por categoria. |
| **Pluggy Connect** | Tela de consentimento do banco, dentro do app. |
| **expo-notifications** | Push do "A classificar" e dos avisos de consentimento. |
| **expo-secure-store + expo-local-authentication** | Tokens guardados com segurança e desbloqueio por biometria. |
| **EAS Build / Submit** | Gera os binários e publica nas lojas. |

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
  - clientes da Pluggy (atrás de `IOpenFinanceProvider`, para dar para trocar de agregador);
  - cliente da Claude API;
  - cliente das APIs do Bacen.
- **`PragFy.Api`:**
  - endpoints;
  - autenticação com **ASP.NET Core Identity** e tokens bearer (cadastro, login e refresh);
  - validação das entradas;
  - **OpenAPI nativo** em `/openapi/v1.json`;
  - health checks em `/health` e `/alive`.
- **Jobs com Hangfire** (armazenados no próprio PostgreSQL):
  - sincronizar as contas após o webhook;
  - categorizar;
  - avisar quando um consentimento está para vencer;
  - gerar a análise mensal no dia 1.
- **.NET Aspire:** no desenvolvimento, `dotnet run --project src/PragFy.AppHost` sobe o PostgreSQL (em Docker) e a API. Também abre um painel com logs, traces e o estado de cada serviço.

## Banco: PostgreSQL

- **Migrations do EF Core** ficam versionadas em `src/PragFy.Infrastructure/Migrations`.
- **Dinheiro:** sempre `numeric(14,2)` (`decimal` no C#), nunca ponto flutuante.
- **Dados sensíveis:** o texto livre do diagnóstico e os identificadores da Pluggy são criptografados na aplicação (ASP.NET Data Protection).
- **Tabelas principais:**

| Tabela | Conteúdo |
|---|---|
| `usuarios` | Conta do ASP.NET Core Identity |
| `grupos`, `categorias` | Essencial, Dá para ajustar, Custo do dinheiro, Risco, Pagamento de dívidas; categorias de receita e despesa |
| `conexoes` | Item da Pluggy, banco, status, validade do consentimento |
| `contas` | Contas e cartões de cada conexão |
| `transacoes` | Descrição bruta, valor, data, categoria, `origem_categoria` (pluggy, regra, ia ou usuario), `pendente` |
| `regras_categoria` | "Lembrar para as próximas": padrão da descrição → categoria |
| `dividas` | Saldo, juros ao mês, parcela, tipo (cara ou média), origem (Pluggy ou informada) |
| `diagnosticos` | Respostas do formulário e texto livre |
| `planos` | Fase, estratégia, uso do 13º, economias escolhidas |
| `economias_sugeridas`, `metas_reserva`, `analises_mensais` | Saídas do domínio e da IA |
| `notificacoes`, `conversas_ia` | Avisos ao usuário e histórico do "Pergunte à IA" |

## Open Finance

**Por que não falar direto com os bancos ou com o Bacen:** no Open Finance Brasil, os bancos expõem as APIs com os dados dos clientes. Só que só pode recebê-los uma **instituição autorizada pelo Banco Central**, cadastrada no Diretório de Participantes e com os certificados e o padrão de segurança (FAPI) do Open Finance. O Banco Central regula o sistema, mas não entrega dados de clientes.

**Como o PragFy acessa os dados: um agregador regulado, a [Pluggy](https://pluggy.ai).** Ela tem a autorização e oferece uma API única para mais de 220 instituições. O fluxo:

1. A API pede um **connect token** à Pluggy, e o app abre o **Pluggy Connect**. O usuário escolhe o banco e autoriza no próprio banco.
2. A Pluggy devolve um `itemId`, e a API grava a conexão.
3. **Webhooks** (`item/updated`, `transactions/created`) disparam um job que busca contas, transações, faturas do cartão e empréstimos.
   - Empréstimos e o saldo rotativo do cartão viram registros em `dividas`, com saldo e juros.
   - O ID externo de cada transação é a chave de idempotência, então nada é duplicado.
4. Antes de o consentimento vencer, o usuário recebe um aviso para renovar.

**Ambientes da Pluggy:**
- **Desenvolvimento:** o **sandbox** da Pluggy é gratuito e tem bancos de teste.
- **Produção:** exige CNPJ e contrato com a Pluggy.

**Dados abertos do Banco Central** (sem autenticação):
- **SGS:** Selic, CDI e IPCA, para a educação, as metas da reserva e a carteira.
- **Taxas de juros por instituição e modalidade:** comparam os juros da dívida do usuário com a média do mercado e com a do próprio banco. Isso alimenta a tela "Renegociar".

## Categorização

Toda transação passa pelas etapas abaixo, em ordem, até ter uma categoria:

1. **Categoria da Pluggy**, convertida para a categoria do PragFy por uma tabela de mapeamento.
2. **Regras do usuário**, criadas com "lembrar para as próximas".
3. **Sobrou sem categoria:**
   - a IA sugere uma categoria e explica o porquê;
   - a transação fica `pendente`;
   - o usuário recebe um push, por exemplo: "Chegou um Pix de R$ 150. O que é essa entrada?".

A IA só sugere. A categoria final é sempre do usuário ou de uma regra que ele mesmo criou.

## IA: Claude API

- **Integração:** SDK oficial em C# (NuGet `Anthropic`), no `PragFy.Infrastructure`.
- **Modelo:** `claude-opus-5-5` (US$ 4 por milhão de tokens de entrada e US$ 20 por milhão de saída). A profundidade de cada tarefa é ajustada com `effort`.

| Tarefa | Effort | Formato |
|---|---|---|
| Sugerir categoria das pendentes | `low` | Saída estruturada: categoria, confiança, porquê |
| Leitura do diagnóstico e do texto livre | `high` | Saída estruturada: situação, fase sugerida, pontos de atenção |
| Sugestões de economia | `medium` | Saída estruturada: categoria, valor atual, valor sugerido, dificuldade, detalhe |
| Análise mensal | `medium` | **Batch API** (50% mais barata), no dia 1, para todos os usuários |
| Pergunte à IA | `medium` | Resposta em **streaming**, com o contexto da classe ou da dívida |

**Regras de uso da IA:**
- **Prompt de sistema fixo, com cache (prompt caching).** Ele traz as regras do PragFy (não indicar produtos, tom sem julgamento, como tratar apostas, linguagem simples) e a lista de categorias. O que muda por usuário vem depois do trecho em cache.
- **Respostas estruturadas e validadas.** Tudo o que o app mostra vem em JSON com schema, e a API valida antes de salvar.
- **Recusas:** usar `fallbacks: "default"` e tratar `stop_reason = refusal`.
- **LGPD:** a IA recebe o mínimo necessário. Nada de CPF, nome ou número de conta; as descrições são pseudonimizadas.
- **Custo:** se a categorização em volume pesar, ela pode passar para o `claude-haiku-5-5`, depois de medir.

## Infra e operação

- **Azure, região Brazil South:**
  - Azure Container Apps para a API;
  - Azure Database for PostgreSQL Flexible Server para o banco;
  - Key Vault para os segredos;
  - Application Insights para logs e erros.
- **Segredos nunca entram no Git.** No desenvolvimento ficam no `dotnet user-secrets`; em produção, no Key Vault.
- **CI/CD com GitHub Actions:**
  - build e testes do .NET e checagem de tipos do app a cada PR;
  - deploy da API no merge para a `main` (Marco 6);
  - EAS Build para as lojas.
- **LGPD:**
  - termos e política de privacidade;
  - consentimento explícito;
  - exportar e excluir a conta, o que também revoga a conexão na Pluggy;
  - logs sem dados pessoais;
  - um encarregado de dados (DPO).

## Como rodar no desenvolvimento

Pré-requisitos: .NET 10 SDK, Node.js LTS e Docker Desktop aberto.

```bash
dotnet run --project src/PragFy.AppHost     # sobe PostgreSQL + API e abre o painel do Aspire
cd apps/mobile && npm install && npx expo start   # app: "w" abre no navegador; o Expo Go abre no celular
dotnet test                                  # testes
```

## Marcos

1. **Fundação:** repositório, solution .NET com Aspire e PostgreSQL, primeira migration, app Expo com Expo Router e CI.
2. **Contas e onboarding:** cadastro, login, onboarding e diagnóstico (formulário e texto livre).
3. **Open Finance:** Pluggy Connect → webhook → sincronização → categorização → "A classificar" com push.
4. **Regras do domínio:** fases, plano de dívidas, Renegociar (com os juros médios do Bacen), reserva em metas e carteira por proporção.
5. **IA:** leitura do diagnóstico, economias, análise mensal e "Pergunte à IA".
6. **Produção:** Azure, LGPD, monitoramento, contrato de produção com a Pluggy e publicação nas lojas.
