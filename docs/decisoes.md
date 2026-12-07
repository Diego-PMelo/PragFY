# Decisões em vigor

Este arquivo guarda **só o que vale hoje**: cada decisão, com o motivo em poucas linhas. Quando uma decisão muda, o texto dela é reescrito aqui; o caminho até ela fica no histórico do Git. Como o app é construído está em [`arquitetura.md`](arquitetura.md).

**Sumário**

- **Produto e edições:** [1. Duas edições](#1-duas-edições-uma-base-de-código) · [2. Pessoal no PC](#2-edição-pessoal-no-pc-do-dono) · [3. Comercial no Azure](#3-edição-comercial-no-azure-brazil-south-sem-custo) · [4. Credenciais por conta](#4-cada-conta-com-o-próprio-meu-pluggy-e-cadastro-aberto)
- **Tecnologia:** [5. Back-end](#5-back-end-monolito-modular-em-net-10) · [6. Banco](#6-postgresql) · [7. App](#7-app-em-expo-atualizado-pelo-eas-update) · [8. Desenvolvimento](#8-ambiente-de-desenvolvimento-pelo-aspire) · [9. Open Finance](#9-open-finance-por-agregador-atrás-de-uma-interface) · [10. Meu Pluggy](#10-meu-pluggy-na-edição-pessoal) · [10a. Belvo](#10a-belvo-na-edição-comercial) · [11. IA](#11-ia-pela-claude-api-contas-pelo-código)
- **Como o dinheiro é contado:** [12. Regime de caixa](#12-regime-de-caixa) · [13. Destinos](#13-o-mês-pelos-destinos-do-dinheiro) · [14. Destino de cada transação](#14-o-destino-de-cada-transação) · [15. Empréstimo](#15-o-dinheiro-do-empréstimo-é-entrada) · [16. Fatura](#16-fatura-do-cartão) · [17. Categorias do usuário](#17-categorias-do-usuário) · [18. Extrato](#18-extrato-por-categoria) · [19. Mês típico](#19-plano-pelo-mês-típico) · [20. Evolução](#20-evolução-da-conta)

---

## Produto e edições

### 1. Duas edições, uma base de código

- **Pessoal:** a que existe hoje, para o dono e pessoas próximas, com o Meu Pluggy gratuito.
- **Comercial:** a ideia original, vendável, com o Open Finance pela Belvo (#10a). Começou a ser construída numa versão pequena e funcional (conectar banco pelo app e dados em tempo real), publicada de graça no Azure (#3).

**O que isso exige do código:**

1. **A edição vem da configuração.** Na API, a chave `Edicao` e feature flags (Microsoft.FeatureManagement); no app, as variantes do `app.config.ts` (`APP_VARIANT`) e o `GET /api/config`. Sem fork, sem branch por edição e sem `#if`.
2. **Dados sempre por usuário:** `usuario_id` em toda tabela de dados de usuário, com os filtros globais do EF Core pelo usuário logado (`IUsuarioAtual`).
3. **As diferenças ficam atrás de interfaces** (`IOpenFinanceProvider`, o fluxo de nova conexão). O domínio e as telas de dados não conhecem a edição.
4. **Login completo** com ASP.NET Core Identity.
5. **Privacidade técnica:** exportar e apagar os dados de um usuário, logs sem dados pessoais e campos sensíveis criptografados. A parte formal da LGPD fica para a Comercial.
6. **O custo da IA é medido por usuário,** como base para precificar a Comercial.
7. **A Comercial cresce aos poucos:** primeiro o widget de conexão, os webhooks e a publicação gratuita; cobrança, painel administrativo e lojas ficam para depois.
8. **O que existe × o que o usuário usa.** A edição e o servidor dizem o que existe (flags e serviços configurados, em `GET /api/config`). O usuário escolhe o que usa: a IA e as notificações são preferências da conta (`ia_ativada` e `notificacoes_ativadas`, ligadas por padrão, em `PUT /api/eu/preferencias`). A API respeita as duas camadas: com a IA desligada, nenhum dado do usuário vai para ela, nem pelos jobs. Uma função que alguém pode não querer vira preferência; uma que depende do plano ou da edição vira flag.

**Por quê:** a Comercial deve nascer somando uma implementação de `IOpenFinanceProvider`, telas e flags, sem reescrever o domínio, o banco ou a IA. Cada edição roda numa instância separada, e os dados nunca se misturam.

### 2. Edição Pessoal no PC do dono

1. **API, PostgreSQL e painel em Docker Compose** (`deploy/pessoal/compose.yaml`), com a mesma imagem que a Comercial usaria (`src/PragFy.Api/Dockerfile`).
   - `restart: unless-stopped`: tudo volta quando o Docker Desktop abre.
   - Os jobs perdidos com o PC desligado rodam quando a API volta.
   - As migrations rodam na inicialização (`Banco:AplicarMigrations`), seguro com uma instância só.
2. **Rede pelo Tailscale (gratuito).** As portas abrem só em 127.0.0.1, e o `tailscale serve` publica a API com HTTPS num endereço `*.ts.net` que só os aparelhos da rede enxergam. Nada fica exposto na internet.
3. **Segredos num `.env` fora do Git,** criado pelo `configurar.ps1`.
4. **Monitoramento pelo painel do Aspire** (OpenTelemetry). O `/health` serve ao healthcheck, e os avisos de conexão com problema chegam por push.
5. **Backup com `pg_dump`** (`backup.ps1`, guarda os 14 mais novos; `restaurar.ps1` restaura). Na Pessoal, o backup também é a exportação dos dados; apagar a conta está no app.
6. **Push pelo serviço do Expo com FCM,** ambos gratuitos.
7. **App instalado como APK** do EAS (perfil `pessoal`), apontando para o endereço do Tailscale. Sem publicação nas lojas.
8. **Sem webhooks do Meu Pluggy:** precisariam de um endereço público. A sincronização diária e o "Sincronizar agora" bastam.

**Por quê:** custo zero e dados financeiros reais fora da internet. O Azure cobra todo mês, a VM gratuita da Oracle tem capacidade incerta, e os PaaS gratuitos dormem sem acesso, o que interrompe os jobs. O preço aceito: a API só responde com o PC ligado, e o backup fica no mesmo disco, a não ser que `-Pasta` aponte para outro.

### 3. Edição Comercial no Azure, Brazil South, sem custo

Primeira versão, **sem gastar nada**, pela conta Azure for Students (sem cartão):

1. **API no Azure Container Apps,** a mesma imagem da Pessoal, com `PragFy__Edicao=Comercial`. Escala até zero: só roda quando chega uma requisição (o app aberto ou um webhook da Belvo), dentro da cota grátis mensal. A primeira resposta depois de um tempo parada demora alguns segundos, e o job das 7h roda quando a API acordar.
2. **PostgreSQL Flexible Server B1MS,** grátis por 12 meses.
3. **Imagem no GitHub Container Registry,** porque o Azure Container Registry é pago. Deploy pelo GitHub Actions com login OIDC.
4. **Segredos como secrets do Container Apps.** Key Vault e Application Insights ficam para quando houver receita.
5. **Alerta de orçamento de US$ 1.** Sem cartão, nada é cobrado em dinheiro: o que passar da cota sai do crédito, e quando ele acaba os serviços param.

Tudo na região **Brazil South**.

**Por quê:** os dados de brasileiros ficam no Brasil (LGPD), a integração com .NET é direta, e o Azure for Students não pede cartão. A Comercial precisa de endereço público para os webhooks da Belvo, o que a Pessoal no PC (só Tailscale) não tem.

### 4. Cada conta com o próprio Meu Pluggy, e cadastro aberto

1. **Cada conta guarda as próprias credenciais do Meu Pluggy** (`credenciais_pluggy`, uma por conta).
   - `PUT /api/eu/meu-pluggy` confere o Client ID e o Client Secret na Pluggy antes de guardar; uma credencial recusada não é salva.
   - `GET /api/eu/meu-pluggy` diz se a conta tem credenciais, de onde vêm e o fim do Client ID. **O secret nunca volta para o app.**
2. **O secret fica criptografado com AES-256-GCM** (`CofreDeSegredos`). A chave fica fora do banco (`CHAVE_SEGREDOS` no `.env`), e o texto cifrado é ligado ao id da conta: copiá-lo para outra conta não o abre.
3. **Toda chamada à Pluggy usa a credencial da conta dona da conexão,** na requisição e no job diário. A API key da Pluggy é guardada por credencial.
4. **As credenciais do `.env` valem só para a conta do dono** (a primeira criada), e só enquanto ela não cadastra as próprias no app.
5. **O cadastro fica aberto** (`CADASTRO_ABERTO`, ligado por padrão), sem convite: o servidor só é alcançável pelo Tailscale e cada conta lê só o próprio Meu Pluggy. Com `CADASTRO_ABERTO=false`, só a conta do dono pode ser criada.
6. **No app, o cadastro tem dois passos:** a conta, e depois "Seu Meu Pluggy" (com "Fazer depois"). Em Bancos conectados dá para trocar as credenciais, por exemplo quando o secret vence. "Conectar" fica desativado até a conta ter credenciais.

**Por quê:** a Pluggy só mostra um item para a credencial que o criou, então a família só usa o mesmo servidor com credenciais próprias. Guardá-las só no celular perderia a sincronização das 7h; o servidor já guarda as transações que essa credencial lê. A `CHAVE_SEGREDOS` precisa ir junto com os backups; sem ela, cada conta cola as credenciais de novo, sem perder dados. A IA usa a chave do servidor para todas as contas, com o uso registrado por conta.

---

## Tecnologia

### 5. Back-end: monolito modular em .NET 10

Um serviço em ASP.NET Core (.NET 10, LTS), dividido em `Api`, `Domain` (regras puras), `Infrastructure` (banco e clientes externos) e `AppHost` (.NET Aspire, para o desenvolvimento). Os jobs rodam com **Hangfire** no mesmo processo, guardados no PostgreSQL.

**Por quê:** um deploy, um banco e um painel, simples para uma pessoa operar. O `Domain` não depende de nada externo, então as regras de dinheiro têm testes rápidos. Um módulo que precise escalar sozinho pode virar serviço depois.

### 6. PostgreSQL

PostgreSQL com EF Core + Npgsql e migrations versionadas. Dinheiro em `numeric(14,2)`.

**Por quê:** dados relacionais, tipos exatos para dinheiro, gratuito em Docker, versão gerenciada no Brasil, e o Hangfire usa o mesmo banco.

### 7. App em Expo, atualizado pelo EAS Update

- **Expo** (React Native + TypeScript) com **Expo Router**: um código para Android, iOS e web.
- **Dados:** TanStack Query, com os tipos gerados do OpenAPI da API (`npm run gerar:api`).
- **Atualização:** o JavaScript vai pelo **EAS Update** (canal `pessoal`). O `runtimeVersion` segue a versão do app, então só uma mudança nativa pede APK novo.
- **Sem bibliotecas nativas para o que dá para fazer em JavaScript:** os gráficos são feitos com `View`, sem `react-native-svg`, para chegarem ao celular por atualização.

**Por quê:** um código só, push nativo e atualização sem reinstalar. A publicação nas lojas (Apple US$ 99 por ano, Google US$ 25) fica para a Comercial.

### 8. Ambiente de desenvolvimento pelo Aspire

`dotnet run --project src/PragFy.AppHost` sobe a API e **um** container de PostgreSQL (`pragfy-dev-postgres`), com os dados no volume `pragfy-postgres-data`. Ao parar o AppHost, o container é removido; o volume fica. Segredos de desenvolvimento no `dotnet user-secrets`, nunca no Git.

**Por quê:** o Docker não acumula containers a cada execução, e os dados de teste sobrevivem entre uma execução e outra.

### 9. Open Finance por agregador, atrás de uma interface

- **Agregador regulado:** só instituições autorizadas pelo Banco Central recebem dados das APIs dos bancos. Uma licença própria só faz sentido com escala (capital, compliance, certificação).
- **Isolamento:** todo acesso passa por `IOpenFinanceProvider`. Na Pessoal é o `MeuPluggyProvider`, na Comercial o `BelvoProvider`, escolhido pela `Edicao`. Trocar de agregador não mexe no resto.
- **Dados abertos do Banco Central** (juros por instituição, SGS) são consumidos direto, porque não exigem autorização.

### 10. Meu Pluggy na edição Pessoal

- **Integração:** a API da Pluggy lê os items criados pelo conector **MeuPluggy**, com credenciais de uma aplicação no Dashboard da Pluggy (gratuito, para os próprios dados e uso não comercial; [guia oficial](https://docs.pluggy.ai/en/docs/guides/meu-pluggy-personal-use)).
- **Cliente HTTP próprio** (`ClientePluggy`), escrito a partir do OpenAPI da Pluggy. O `Pluggy.SDK` não documenta a renovação da API key nem as transações v2 com cursor.
- **Conexões:** os bancos são conectados no meu.pluggy.ai; os `itemId` são cadastrados no PragFy, porque a API não lista os items de uma conta Meu Pluggy. Um `itemId` pertence a uma conta só.
- **Sincronização:** um job diário, mais o botão "Sincronizar agora".
- **Testes:** respostas da Pluggy gravadas ou simuladas, nunca dados reais.
- **Limites aceitos:** até 5 bancos; atraso de até um dia; a autorização vence em 1 ano e o Client Secret em 180 dias, e o app avisa antes.

O Meu Pluggy não serve para vender a terceiros: a Comercial usa a Belvo (#10a).

### 10a. Belvo na edição Comercial

- **Por que a Belvo:** a Pluggy paga custa a partir de R$ 2.500/mês. A Belvo tem sandbox gratuito, programa de créditos para startups e cobre o que o PragFy usa (contas, transações, faturas, investimentos e os dados de empréstimo nas contas).
- **Conexão dentro do app:** o usuário informa o CPF, escolhe o banco no widget da Belvo, aprova no app do banco e volta ao PragFy. Ninguém cria conta em outra ferramenta.
  - O CPF vai só para a Belvo, no pedido do token do widget, e **não fica guardado** no PragFy.
  - Cada conta do PragFy tem um `external_id` na Belvo (o id da conta). Depois do widget, a API busca na Belvo os links desse `external_id` e cadastra os novos: o app nunca informa qual link é dele.
  - O retorno do widget passa por `GET /api/conexoes/belvo/retorno`, que só redireciona para esquemas do próprio app (`pragfy-comercial:`, `exp:`), nunca para sites.
- **Tempo real por webhooks** (`POST /api/webhooks/belvo`, com um token só nosso): a cada aviso de dados novos, a API sincroniza aquela conexão na hora; nos avisos de consentimento vencido, marca a conexão e avisa por push. A Belvo só tem dados novos quando atualiza o banco, então "tempo real" é "assim que a Belvo souber". O job das 7h continua como rede de segurança.
- **Só leituras (GET):** a sincronização lê o que a Belvo já guardou, sem pedir atualização ao banco, para não gastar o limite mensal de consultas do Open Finance.
- **Vocabulário do domínio:** o `BelvoProvider` traduz para os nomes que o domínio já usa (categorias, tipos de empréstimo e de investimento, status), então nenhuma regra de dinheiro conhece a Belvo.
- **Apagar a conexão** apaga o link na Belvo, o que revoga o consentimento. O app mostra o link do portal da Belvo, onde o usuário vê e revoga os consentimentos, como a regulação exige.

### 11. IA pela Claude API, contas pelo código

- **Tarefas:** interpretar o diagnóstico e o texto livre, sugerir economias e categorias, gerar a análise mensal e responder dúvidas educativas.
- **Integração:** SDK oficial em C# (`Anthropic`), modelo `claude-opus-5-5`, `effort` por tarefa, saídas estruturadas (JSON com schema) validadas antes de salvar.
- **Custo:** prompt de sistema fixo com cache e Batch API para a análise mensal. A categorização em volume pode ir para o `claude-haiku-5-5`, depois de medir.
- **A IA nunca calcula valores.** Recebe os números prontos do domínio, que tem testes.
- **O mínimo de dados:** só categorias e valores. Sem CPF, número de conta ou nomes de pessoas e lojas.
- **Investimentos:** só proporções por classe, nunca produtos (regra da CVM).

---

## Como o dinheiro é contado

### 12. Regime de caixa

O mês conta o dinheiro **quando ele entra ou sai da conta**.

- As transações do cartão de crédito (`Transacao.NoCartao`) não contam no mês, nem o estorno no cartão.
- O pagamento da fatura, saindo da conta, conta no Saiu, em Dívidas. Ele é reconhecido pela descrição, como os bancos escrevem ("Pagamento de fatura", "Pagamento recebido" no cartão), sem comparar valores.
- A regra fica num ponto só, `Destinos.DaTransacao`, usado pelo resumo do mês, pelo extrato, pelo mês típico e pela evolução.

**Por quê:** o Saiu bate com o dinheiro que de fato saiu da conta, e nada conta duas vezes. As compras no cartão continuam com categoria, para a fatura e para as sugestões de economia.

### 13. O mês pelos destinos do dinheiro

1. **O mês em três linhas**, como numa planilha:
   - **Entrou.**
   - **Saiu:** só o que saiu da conta para gastos, em **Contas da vida**, **Serviços**, **Transações**, **Outros** e **Dívidas**, cada um com o % do que entrou e as categorias como 2º nível.
   - **Investido:** caixinha e investimentos, menos os resgates. Não é gasto.
   
   O que sobrou na conta não aparece no mês: com dinheiro de meses anteriores, ele não ajuda a ler o mês.
2. **O mês real e o mês normal do plano** usam os mesmos destinos, cores e barra.
3. **Saldo e dívidas ficam fora do mês.** O Início abre com o saldo, com o investido numa linha menor. O cartão Dívidas lista cada empréstimo e o limite usado do cartão, com a fatura atual separada das parcelas futuras. A parte guardada (poupança, caixinha e renda fixa bancária) é a reserva do plano.
4. **Cada aba responde uma pergunta:** Início (o saldo, o mês, as dívidas, o mês fechado e a fase), Extrato (o que aconteceu), Plano (o que fazer) e Conta.
5. **Fixo, variável e fora do padrão** são do cálculo do plano, não da lista de transações. A correção fica recolhida na tela da transação.

**Por quê:** cada número aparece uma vez por tela, com um nome só. O que entra em cada destino vem do grupo da categoria, e um teste falha se uma categoria de gasto ficar sem destino.

### 14. O destino de cada transação

As saídas são verificadas nesta ordem:

1. **Serviço online conhecido → Serviços,** qualquer que seja o meio (cartão, débito ou Pix). Reconhecido pelo nome (`Servicos.Reconhecer`) em Delivery, Transporte por app, Streaming, Apps e jogos e Compras online, só serviços nacionais cujo nome vem sempre igual. O nome do serviço não é gravado: é calculado pela descrição. O **iFood Pago** fica de fora: é o banco por onde restaurantes da cidade recebem.
2. **Pix e TED → Transações,** em "Transações (PIX)" e "Transações (TED)", para pessoas e empresas, nos dois sentidos (DOC e TEF contam como TED). O meio e a contraparte vêm do `paymentData` da Pluggy ou da descrição; "Transferência enviada/recebida" sem o meio conta como Pix.
   - **Ficam de fora:** Pix entre as próprias contas, fatura, caixinha, reembolso e a entrada que o banco reconhece como salário ou benefício. O Pix recebido de um serviço (reembolso da Uber) é entrada.
3. **Débito → Transações,** como "Débito · categoria", para as categorias de Contas da vida e de Outros. O débito é um meio (`TransferenciaEntrePessoas.Debito`), reconhecido pelo `paymentMethod` ou pela descrição (o Nubank manda "OTHER"). A categoria continua vindo do estabelecimento.
4. **O resto vai pelo grupo da categoria.** **Outros** guarda o que não dá para reconhecer com segurança: Restaurantes e lanches, Lazer, Vestuário, Outros gastos e Apostas.

**Não existe "acerto com pessoas".** Ligar um Pix de repasse a um empréstimo exigiria adivinhar a intenção de cada Pix e errava com valores parecidos. O que o dono faz com o dinheiro é só mais uma saída.

### 15. O dinheiro do empréstimo é entrada

- O crédito do empréstimo entra no Entrou, na categoria "Empréstimo" (marcada `ForaDoPlano`), e o saldo devedor aparece em Dívidas. Só as parcelas contam como saída, quando caem.
- É reconhecido sozinho quando bate com um contrato do `/loans` da Pluggy: até 3 dias da data e entre 90% e 100% do valor. Sem isso, vale a descrição ou uma regra do usuário.
- Fica fora do mês típico, porque não é renda.

**Por quê:** pegar um empréstimo para repassar deixava o mês no vermelho (o repasse saía e o crédito não entrava). Assim a conta fecha como numa planilha: o Entrou e o Saiu ficam altos no mesmo mês.

### 16. Fatura do cartão

- **Fatura paga:** o ciclo que fechou antes do pagamento, com o valor pago como total (`GET /api/cartao/fatura/paga/{transacaoId}`).
- **Fatura atual:** entre o fechamento e o vencimento, enquanto não é paga, é a que **fechou**, porque é ela que o banco cobra. O que já caiu no ciclo seguinte aparece à parte. Depois do pagamento ou do vencimento, volta a ser a aberta.
- **As compras vêm por categoria,** com o nome do serviço. A diferença entre o valor e a soma dos itens fica em "Outros lançamentos" (no Nubank, lançamentos que não chegam pela Pluggy).
- No extrato, as compras do cartão ficam numa seção à parte, "No cartão · vai para a fatura".

### 17. Categorias do usuário

- O usuário cria categorias (nome, ícone Ionicons e cor) pelo "+" de cada seção da troca de categoria. Só ele vê e usa.
- **O id carrega o grupo** (`u.<grupo>.<6 letras>`), então `CatalogoCategorias.Obter` resolve tipo e destino sem ir ao banco, e todas as regras do domínio funcionam igual.
- Como um id `u.` não está no catálogo, as tabelas não têm FK para `categorias`: o código valida que a categoria existe no catálogo ou é do próprio usuário.
- Apagar remove as regras "lembrar" e as sugestões de economia dela; as transações voltam para a classificação automática.

### 18. Extrato por categoria

- O extrato é dividido em seções por categoria, com o total de cada uma.
- **Em todas as seções, as transações com o mesmo nome viram uma linha por sentido,** com a soma e a quantidade ("iFood · 18 pedidos"); tocar abre cada uma.
- A sincronização reaplica as regras no histórico, então uma regra nova muda os meses antigos sozinha.

**Por quê:** saber quanto foi para uma pessoa, um serviço ou uma loja no mês sem somar à mão.

### 19. Plano pelo mês típico

1. **O plano usa o mês típico dos últimos 6 meses completos** (`AnaliseDePadroes`, domínio puro).
   - **Fixo:** um grupo (sentido + descrição normalizada, ou a pessoa no Pix) presente em pelo menos 2/3 dos meses, no mínimo 3.
   - **Valor típico:** a média do valor normal; num mês acima de 1,5× a mediana, entra a mediana, e o excesso aparece em "Ficou fora do mês típico".
   - **Variável:** a média dos totais do mês, com o mesmo teto.
2. **Renda extra é categoria** (Férias, 13º salário, Saque-aniversário do FGTS): fica fora do mês típico, e o plano sugere o destino dela pela fase.
3. **O usuário corrige:** "Fixo todo mês" ou "Variável" valem para o grupo (`RegraNatureza`); "Só desta vez", para uma transação.
4. **Reserva = poupança + caixinhas e investimentos.**
5. **Com menos de 3 meses de histórico,** vale a média simples; sem Open Finance, o diagnóstico.
6. O mês típico segue o regime de caixa (12), mas olha as compras do cartão para achar os fixos da fatura (assinaturas), sem somá-las no custo de vida.

**Por quê:** a média simples confundia um gasto ou uma renda pontual com o mês normal. A mediana com teto não deixa um valor atípico puxar o plano, e nada some. Limite aceito: um gasto fixo novo só vira fixo no 3º mês.

### 20. Evolução da conta

- **Só meses fechados,** pelas mesmas contas do resumo do mês, a partir do primeiro mês com dados (antes, o banco não estava conectado e o zero enganaria). O Início mostra o último mês fechado comparado com o anterior, e o cartão abre a tela Evolução da conta.
- **As séries:** Receitas (o Entrou), Despesas (o Saiu sem Dívidas), Dívidas (o que foi **pago** no mês, não o saldo devedor) e Investido.
- **O gráfico:** eixo y a partir do zero, com marcas redondas e folga acima do maior valor, para que a altura compare valores de verdade; rola na horizontal quando os meses não cabem e abre no mais recente; mês abreviado, com o ano só fora do ano atual.
- **A comparação** sempre põe o mês anterior à esquerda e o posterior à direita, na ordem do tempo.
