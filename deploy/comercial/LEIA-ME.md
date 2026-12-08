# Edição Comercial no Azure

A Comercial roda no **Azure for Students**, sem custo e sem cartão (docs/decisoes.md #3):

| O quê | Recurso | Por que não custa |
|---|---|---|
| API | Container Apps, de 0 a 1 réplica (0,25 vCPU, 0,5 GiB) | A cota grátis mensal (180 mil vCPU-s) dá umas 200 horas ativas. Parada, não consome. |
| Banco | PostgreSQL Flexible B1MS, 32 GB | Grátis por 12 meses (750 h/mês). |
| Imagem | GitHub Container Registry (ghcr.io) | O ACR seria pago. |
| Logs | Ao vivo, sem Log Analytics | O Log Analytics cobra por GB. |
| Aviso | Orçamento de US$ 1 | Avisa por e-mail qualquer gasto. |

Se algo passar da cota, o gasto sai do crédito do Azure for Students. Quando o crédito acaba, os serviços param, sem cobrança em dinheiro.

A edição Pessoal (`deploy/pessoal`, no PC, porta 5090) não muda e pode rodar ao mesmo tempo.

**Open Finance:** o agregador da Comercial ainda não foi escolhido. Até lá, ela usa o Meu Pluggy, como a Pessoal: cada conta cadastra as próprias credenciais no app.

## Primeira vez

1. **Azure CLI:** instale com `winget install Microsoft.AzureCLI`, abra um terminal novo e rode `az login` com a conta do Azure for Students.
2. **Infra:**
   ```powershell
   cd deploy\comercial
   .\criar-infra.ps1 -ConfigurarGitHub
   ```
   - O script cria o banco, o app e o alerta de orçamento.
   - Com `-ConfigurarGitHub`, cria também o login do GitHub Actions por OIDC e mostra os comandos `gh variable set` para cadastrar.
   - A senha do banco e a chave dos segredos ficam em `deploy\comercial\.env`, fora do Git.
   - Se o Azure recusar a região (algumas assinaturas de estudante limitam as regiões), rode de novo com `-Local eastus2`.
3. **Primeiro deploy**, de um destes jeitos:
   - Mescle um PR na `main` que mexa na API, ou rode o workflow *Deploy Comercial* na aba Actions.
   - Ou rode `.\publicar.ps1` nesta pasta. Antes, faça `docker login ghcr.io` com um token do GitHub (classic) com `write:packages`.
4. **Imagem pública:** depois do primeiro envio, no GitHub, abra *Packages > pragfy-api > Package settings* e mude a visibilidade para **Public**. Faça isso só se o pacote ainda estiver privado. Assim, o Container Apps baixa a imagem sem senha. A imagem não tem segredos: eles entram pelo Container Apps.
5. **App:**
   1. Em `apps\mobile`, aponte o ambiente *preview* do EAS para a API (o `criar-infra.ps1` mostra o comando).
   2. Gere o APK com `npx eas-cli build --profile comercial --platform android`. O EAS devolve um link de download.
   3. Para atualizações só de JS, rode `npm run publicar:comercial`.

## Dia a dia

- **Publicar a API:** é automático quando um PR que mexe na API entra na `main`. Também dá para rodar `.\publicar.ps1`.
- **Logs ao vivo:** `az containerapp logs show -g pragfy-comercial -n pragfy-api --follow`.
- **Gasto do mês:** *Cost Management* no portal ou a página de créditos do Azure for Students.

## O que a escala até zero muda

- A primeira chamada depois de uns minutos parada leva alguns segundos, porque a API acorda.
- O job das 7h e os pushes pendentes rodam quando a API acordar. O Hangfire executa a ocorrência perdida.
- O app sincroniza os bancos ao abrir, como na Pessoal.
