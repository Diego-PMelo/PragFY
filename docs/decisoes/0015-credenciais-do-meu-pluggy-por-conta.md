# 0015 · Credenciais do Meu Pluggy por conta e cadastro aberto na Pessoal

**Status:** aceita · 12/2026

## Contexto
Até aqui, a edição Pessoal tinha **um único par de credenciais do Meu Pluggy**, o do dono, guardado no servidor (`Pluggy:ClientId` e `Pluggy:ClientSecret`, no `.env`). O cadastro fechava depois da primeira conta.

O dono quer que outras pessoas próximas (a família, por exemplo) usem o mesmo servidor. Cada uma:
1. cria a própria conta no Meu Pluggy;
2. conecta os próprios bancos lá;
3. instala o PragFy e se cadastra.

Com uma credencial só, isso não funciona. A Pluggy só mostra um item para a credencial que o criou, então o item de outra pessoa não abre com a credencial do dono.

Na decisão de onde guardar as credenciais de cada conta, houve duas opções:
- **Só no celular** (Keychain/Keystore), mandadas a cada sincronização. Perde a sincronização diária das 7h e os avisos que dependem dela, porque o servidor não tem a credencial quando o celular não está aberto.
- **No servidor, criptografadas** (a escolhida). O servidor já guarda todas as transações da pessoa, e a credencial só lê esses mesmos dados. Guardá-la só no celular protegeria pouco a mais e custaria a sincronização automática.

## Decisão
1. **Cada conta tem as próprias credenciais do Meu Pluggy** (`CredencialPluggy`, tabela `credenciais_pluggy`, uma por conta, com filtro por usuário).
   - **`PUT /api/eu/meu-pluggy`:** confere o Client ID e o Client Secret na Pluggy (`POST /auth`) antes de guardar. Uma credencial recusada não é salva.
   - **`GET /api/eu/meu-pluggy`:** diz se a conta tem credenciais, de onde vêm e os últimos caracteres do Client ID. **O secret nunca volta para o app.**
2. **O Client Secret fica criptografado com AES-256-GCM** (`CofreDeSegredos`).
   - **A chave fica fora do banco**, em `CHAVE_SEGREDOS` no `.env` (`Segredos:Chave`). Assim, um backup do banco sozinho não abre os segredos.
   - **O texto cifrado é ligado ao dono** (dado associado = id da conta). Copiar o segredo de uma conta para outra não abre.
   - O `configurar.ps1` gera a chave num `.env` novo. O `iniciar.cmd` gera a chave num `.env` antigo que ainda não tem.
3. **Toda chamada à Pluggy usa a credencial da conta dona da conexão** (`FonteDeCredenciaisPluggy`).
   - Na requisição, vale a conta logada. No job diário, cada conexão roda com o usuário dono definido, como antes.
   - A API key da Pluggy fica guardada por credencial (`ChavesApiPluggy`), não mais uma só para o servidor.
4. **As credenciais do servidor (`.env`) valem só para a conta do dono**, que é a conta criada primeiro, e só enquanto ela não cadastra as próprias no app. Nenhuma outra conta lê bancos com a credencial do dono.
5. **O cadastro fica aberto na Pessoal** (`CadastroAberto`, ligado por padrão, `CADASTRO_ABERTO` no `.env`).
   - Não há código de convite: o servidor só é alcançável pelo Tailscale ([ADR 0009](0009-pessoal-no-pc-com-tailscale.md)), e cada conta só lê o próprio Meu Pluggy.
   - Com `CADASTRO_ABERTO=false`, volta a regra antiga: só a conta do dono pode ser criada.
6. **No app, o cadastro tem dois passos:** a conta (nome, e-mail e senha) e depois "Seu Meu Pluggy" (Client ID e Client Secret), com o link do dashboard da Pluggy e a opção "Fazer depois".
   - Em **Bancos conectados**, o cartão "Seu Meu Pluggy" mostra as credenciais em uso e permite trocá-las, por exemplo quando o secret vence (180 dias).
   - "Conectar" fica desativado até a conta ter credenciais.

## Consequências
- **Outra pessoa só usa o PragFy se o aparelho dela alcançar o servidor.** É preciso compartilhar a máquina com ela pelo Tailscale ou colocar o aparelho dela na sua rede do Tailscale.
- **A chave `CHAVE_SEGREDOS` precisa ir junto com os backups do banco.** Sem ela, as credenciais guardadas não abrem: cada conta precisa colar as dela de novo. Os dados dos bancos não se perdem.
- **A IA usa a chave do servidor para todas as contas,** então o custo é do dono. O uso já é registrado por conta.
- **Junto com a regra de que um `itemId` pertence a uma conta só** (PR anterior), uma conta não lê o banco de outra nem colando o `itemId` dela.
- **A conta do dono não muda nada:** segue com as credenciais do `.env` até cadastrar as próprias no app, se quiser.
