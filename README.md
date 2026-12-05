# PragFy — Seu dinheiro, sem mistério

Startup **PragFy** (Startup One · FIAP 2TDS).

## O problema

A maioria dos brasileiros não tem sobra no fim do mês, e muitos estão endividados no cartão, no cheque especial ou no carnê. Os apps de finanças costumam partir de quem já tem dinheiro para investir.

## A solução

O PragFy conecta as contas pelo **Open Finance** e usa **IA para entender a situação real** de cada pessoa. Ele mostra **onde dá para economizar** e monta o plano da fase em que ela está:

| Fase | Para quem | O que o app faz |
|---|---|---|
| 1 · Sair do vermelho | Quem tem dívidas caras | Diz que não é hora de investir e monta um plano de quitação: simulação mês a mês, estratégia (maior juros ou menor dívida), uso do 13º e guia para renegociar |
| 2 · Criar um colchão | Quem não tem dívidas, mas também não tem reserva | Reserva em metas (R$ 500 → 1 mês → 3 meses de gastos), com prazo calculado a partir das economias |
| 3 · Fazer o dinheiro crescer | Quem já tem sobra e reserva | Proporção da carteira por classe de investimento, ajustada pela IA |

> O PragFy não indica produtos financeiros: mostra proporções, caminhos e explicações para o usuário decidir.

## Repositório

```
apps/mobile/     app em React Native + Expo (Android, iOS e web)
src/             API em .NET 10: Api, Domain, Infrastructure, AppHost (Aspire) e ServiceDefaults
tests/           testes do domínio e da API
deploy/pessoal/  Docker Compose e scripts para usar a edição Pessoal no dia a dia (iniciar.cmd sobe tudo)
prototipo/       protótipo navegável da fase de prototipação (no ar em https://tiny-squirrel-c134ec.netlify.app)
docs/            arquitetura e decisões
```

A arquitetura, as tecnologias e o motivo de cada escolha estão em [docs/arquitetura.md](docs/arquitetura.md).

## Como rodar

Pré-requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js LTS](https://nodejs.org) e [Docker Desktop](https://www.docker.com/products/docker-desktop/) aberto.

Para subir o PostgreSQL e a API e abrir o painel do Aspire:

```bash
dotnet run --project src/PragFy.AppHost
```

Para rodar o app em outro terminal:

```bash
cd apps/mobile
npm install
npx expo start
```

No terminal do Expo, a tecla `w` abre o app no navegador. Para abrir no celular, leia o QR code com o Expo Go.

> **Windows PowerShell:**
> - Se aparecer "a execução de scripts foi desabilitada neste sistema", use `npx.cmd` e `npm.cmd` no lugar de `npx` e `npm`.
> - Se `npx` não for reconhecido logo depois de instalar o Node, abra um terminal novo.

### Conectar os bancos (Meu Pluggy)

A edição Pessoal lê os seus bancos pelo [Meu Pluggy](https://meu.pluggy.ai), que é gratuito para uso pessoal.

1. No meu.pluggy.ai, conecte seus bancos pelo Open Finance.
2. No [Dashboard da Pluggy](https://dashboard.pluggy.ai), crie uma aplicação e ative o conector **MeuPluggy** (Customization → Connectors).
3. Na página **Demo** da aplicação, clique em "Connect Account", escolha **MeuPluggy** e entre com a sua conta.
4. Grave as credenciais da aplicação na API. Elas ficam fora do Git:

```powershell
dotnet user-secrets set Pluggy:ClientId "SEU_CLIENT_ID" --project src/PragFy.Api
```

```powershell
dotnet user-secrets set Pluggy:ClientSecret "SEU_CLIENT_SECRET" --project src/PragFy.Api
```

5. Reinicie a API. No app, em **Bancos conectados**, cole o Item ID de cada banco, que aparece em "Connected Items" na página Demo.

A sincronização roda no cadastro, pelo botão "Sincronizar agora" e todos os dias às 7h. O painel dos jobs fica em http://localhost:5080/hangfire e só abre na própria máquina.

### Ligar a IA (Claude API)

A leitura do diagnóstico, as sugestões de categoria e de economia, as análises mensais e o "Pergunte à IA" usam a Claude API. Sem a chave, o app funciona normalmente e mostra como ligar a IA.

1. No [Console da Anthropic](https://console.anthropic.com), crie uma chave de API.
2. Grave a chave na API. Ela fica fora do Git:

```powershell
dotnet user-secrets set Anthropic:ApiKey "SUA_CHAVE" --project src/PragFy.Api
```

3. Reinicie a API. O custo estimado do mês aparece em `GET /api/ia/uso`.

> No desenvolvimento, as chaves do Meu Pluggy e da Claude ficam no `dotnet user-secrets`. No uso do dia a dia (abaixo), ficam no `deploy/pessoal/.env`.

## Usar no dia a dia (edição Pessoal)

A edição Pessoal roda de graça no seu PC, em Docker Compose, e o celular chega nela pelo [Tailscale](https://tailscale.com), uma rede privada. Nada fica exposto na internet. O motivo de cada escolha está na [decisão 2](docs/decisoes.md#2-edição-pessoal-no-pc-do-dono).

### 1. Subir a API no PC

> **Atalho:** dois cliques em `deploy/pessoal/iniciar.cmd` fazem tudo desta seção, na ordem certa:
> 1. abrem o Docker Desktop;
> 2. criam o `.env`, se ele ainda não existir;
> 3. sobem o Compose e esperam a API responder;
> 4. publicam a API no Tailscale (passo 2), se ele estiver instalado;
> 5. abrem o app no Expo Go (`npm run celular`) numa janela separada, com o QR code. Para não abrir, use `iniciar.cmd -SemCelular`.
>
> No fim, o script mostra os endereços. Pode rodar sempre que quiser, inclusive depois de um `git pull`: se o Expo já estiver aberto, ele não abre outro.

No Docker Desktop, ligue **Settings → General → Start Docker Desktop when you sign in**. Depois:

```powershell
cd deploy/pessoal
```

```powershell
.\configurar.ps1
```

O script cria o `.env`, com a senha do banco e um **token de configuração** aleatórios, e mostra o token. Guarde-o para o passo 4. Abra o `.env` e preencha `PLUGGY_CLIENT_ID`, `PLUGGY_CLIENT_SECRET` e `ANTHROPIC_API_KEY`. Depois suba tudo:

```powershell
docker compose up -d --build
```

- A API fica em http://localhost:5090. O banco é separado do de desenvolvimento.
- O painel com logs e traces fica em http://localhost:18888. O token de login aparece em `docker compose logs painel`.
- Tudo volta sozinho quando o Docker Desktop abre. Se o PC estiver desligado às 7h, a sincronização roda quando ele ligar.

Para atualizar depois de um `git pull`, rode de novo o `docker compose up -d --build`.

### 2. Ligar o celular pelo Tailscale

1. Instale o Tailscale no PC e no celular Android e entre com a mesma conta nos dois.
2. No [painel do Tailscale](https://login.tailscale.com/admin/dns), ative **MagicDNS** e **HTTPS Certificates**.
3. No PC, publique a API só na sua rede do Tailscale:

```powershell
tailscale serve --bg 5090
```

O comando mostra o endereço, como `https://seu-pc.nome-da-rede.ts.net`. Ele é o endereço da API para o app.

### 3. Gerar o app (APK) com o push

1. **Firebase**, para o push no Android:
   1. No [console do Firebase](https://console.firebase.google.com), crie um projeto e adicione um app Android com o pacote `br.com.pragfy.pessoal`.
   2. Baixe o `google-services.json` para `apps/mobile/`. Ele fica fora do Git.
   3. Em **Configurações → Contas de serviço**, gere uma chave privada (JSON). Ela será enviada ao Expo e nunca vai para o Git.
2. **Expo**, com uma conta gratuita em [expo.dev](https://expo.dev). Em `apps/mobile`, entre na conta e crie o projeto:

```powershell
npx eas-cli@latest login
```

```powershell
npx eas-cli@latest init
```

   O `init` mostra o `projectId`. Coloque-o em `PROJETO_EAS`, no `apps/mobile/app.config.ts`.

3. **Chave do FCM** no Expo. Rode o comando abaixo e escolha Android → production → Google Service Account → FCM V1 → enviar a chave do passo 1.3:

```powershell
npx eas-cli@latest credentials
```

4. **Variáveis do build:**
   - O endereço da API (o do passo 2):

```powershell
npx eas-cli@latest env:set --name EXPO_PUBLIC_API_URL --value https://seu-pc.nome-da-rede.ts.net --environment production --visibility plaintext
```

   - O `google-services.json`, como variável secreta do tipo arquivo:

```powershell
npx eas-cli@latest env:set --name GOOGLE_SERVICES_JSON --type file --value ./google-services.json --environment production --visibility secret
```

5. **Gerar o APK.** Ao terminar, o EAS mostra um link e um QR code para baixar e instalar o APK no celular (permita "instalar apps desconhecidos"):

```powershell
npx eas-cli@latest build -p android --profile pessoal
```

> No plano gratuito do EAS, o build espera numa fila que pode passar de uma hora em horário de pico (veja em https://expo.dev/eas-build-status). Por isso, só gere APK novo quando precisar (abaixo).

### 4. Primeiro acesso

Com o Tailscale ligado no celular, abra o PragFy e crie a sua conta. O app pede o **código de configuração**: é o token que o `configurar.ps1` mostrou. Depois dessa conta, o cadastro fecha. Ao entrar, o app pede permissão para notificações: os avisos ("3 para classificar", "sua análise está pronta") chegam por push.

### Mudanças no app sem esperar a fila do EAS

**Testar na hora, sem build (Expo Go).** Instale o **Expo Go** no celular e ligue o Tailscale. O `iniciar.cmd` já abre o Expo numa janela chamada "PragFy - Expo Go"; para abrir sozinho, rode o comando abaixo em `apps/mobile`. Depois leia o QR code com o Expo Go:

```powershell
npm run celular
```

- O celular carrega o código direto do PC e usa a mesma API do APK.
- Cada arquivo salvo aparece no celular em segundos.
- Só o push não funciona no Expo Go do Android.
- Se o Windows perguntar, permita o Node.js na rede.

**Mandar a correção para o APK instalado (EAS Update).** Quando a mudança é só de código (telas, lógica, textos), não precisa de APK novo:

```powershell
npm run publicar
```

- A atualização vai para o canal `pessoal` em um ou dois minutos, sem fila.
- O app instalado baixa a atualização ao abrir e a aplica na próxima vez que for aberto.

**Quando gerar APK novo.** Só quando mudar algo nativo: uma biblioteca com código nativo, um plugin, uma permissão ou o pacote. Nesse caso, suba a `version` em `apps/mobile/app.config.ts` e rode o `eas build` do passo 3.5. O APK só recebe atualizações feitas para a mesma `version`.

### Backup

Para fazer um backup agora:

```powershell
.\backup.ps1
```

Os backups vão para `%USERPROFILE%\PragFy\backups`, e o script mantém os 14 mais novos. Use `-Pasta` para gravar em outro disco ou numa pasta sincronizada. Para agendar todo dia às 6h30, rode uma vez:

```powershell
Register-ScheduledTask -TaskName "PragFy backup" -Trigger (New-ScheduledTaskTrigger -Daily -At 6:30am) -Action (New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -File "C:\Fiap\PragFy\deploy\pessoal\backup.ps1"')
```

Para restaurar, use o comando abaixo. Ele substitui os dados atuais:

```powershell
.\restaurar.ps1 -Arquivo "$env:USERPROFILE\PragFy\backups\pragfy-AAAA-MM-DD_HHMMSS.dump" -Confirmar
```

## Testes

Para rodar os testes:

```bash
dotnet test
```

---

Diego Pinheiro de Melo · Grupo 65 · 2TDS
