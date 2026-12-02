# 0009 · Edição Pessoal no próprio PC, com Docker Compose e Tailscale

**Status:** aceita · 12/2026 · na edição Pessoal, substitui a [0006](0006-azure-brasil.md), que continua valendo para a Comercial

## Contexto
A [0006](0006-azure-brasil.md) previa o Azure: Container Apps, PostgreSQL Flexible Server, Key Vault e Application Insights. Isso resolve escala, equipe e auditoria, problemas que a edição Pessoal, de um usuário só, não tem. E custa todo mês, mesmo com o crédito de estudante.

O que a Pessoal precisa:
- **API sempre ligada nos horários dos jobs:** sincronização às 7h, análise no dia 1 e push a cada minuto.
- **Acesso pelo celular com HTTPS,** sem expor dados financeiros reais na internet.
- **Custo zero.**

Opções avaliadas:
- **Azure for Students:** paga com o crédito de US$ 100 por ano. Quando o crédito acaba, passa a cobrar.
- **VM gratuita da Oracle (Always Free):** em 2026 o plano foi reduzido para 2 OCPUs e 12 GB, e há relatos de falta de capacidade e de VMs desativadas.
- **PaaS gratuitos (Render e parecidos):** a API dorme sem acesso, e isso interrompe os jobs. O PostgreSQL gratuito expira.

## Decisão
1. **API, PostgreSQL e painel em Docker Compose no PC do dono** (`deploy/pessoal/compose.yaml`).
   - A imagem é a mesma que a Comercial usaria (`src/PragFy.Api/Dockerfile`).
   - `restart: unless-stopped`: tudo volta quando o Docker Desktop abre.
   - Jobs perdidos com o PC desligado rodam quando a API volta: o Hangfire executa uma vez a ocorrência que passou.
   - As migrations rodam na inicialização (`Banco:AplicarMigrations`), o que é seguro com uma instância só.
2. **Rede pelo Tailscale (plano Personal, gratuito).**
   - As portas só abrem em 127.0.0.1.
   - `tailscale serve` publica a API com HTTPS, num endereço `*.ts.net` que só os aparelhos do dono enxergam.
   - Nada fica exposto na internet.
3. **Segredos num `.env` fora do Git,** criado pelo `configurar.ps1`. O Key Vault fica para a Comercial.
4. **Monitoramento pelo painel do Aspire** (container `painel`, OpenTelemetry). O `/health` serve ao healthcheck, e os avisos de conexão com problema chegam por push.
5. **Backup com `pg_dump`** (`backup.ps1`, que mantém os 14 mais novos, agendado no Agendador de Tarefas do Windows). A restauração é feita pelo `restaurar.ps1`.
   - Na Pessoal, o backup também é a exportação dos dados.
   - Apagar a conta está no app (`POST /api/eu/apagar`).
6. **Push pelo serviço do Expo com FCM,** ambos gratuitos.
   - A API registra os celulares (`/api/dispositivos`).
   - Um job leva cada aviso novo ao celular uma vez.
7. **App instalado como APK** por um build do EAS (perfil `pessoal`), apontando para o endereço do Tailscale.
8. **Sem webhooks do Meu Pluggy na Pessoal:** eles precisariam de um endereço público. A sincronização diária e o botão "Sincronizar agora" bastam.

## Consequências
- **Custo zero.** Só a conta do Expo (plano gratuito), o Firebase (gratuito) e o Tailscale (gratuito).
- **Disponibilidade:** a API só responde com o PC ligado. Os avisos e jobs perdidos rodam quando ele volta.
- **Backup:** fica no mesmo disco do banco, por padrão. Para se proteger de pane do disco, aponte `-Pasta` para outro disco ou uma pasta sincronizada.
- **Comercial:** usa a mesma imagem no Azure, como na 0006, com Key Vault, Application Insights e webhooks.
