<#
Cria a infraestrutura da edicao Comercial no Azure for Students, sem custo (docs/decisoes.md #3):
  - grupo de recursos;
  - PostgreSQL Flexible B1MS (gratis por 12 meses: 750 h/mes e 32 GB);
  - ambiente e app do Container Apps com escala ate zero (dentro da cota gratis mensal), sem Log Analytics;
  - alerta de orcamento de US$ 1;
  - com -ConfigurarGitHub, o login do GitHub Actions no Azure por OIDC (sem senha guardada).

Antes: instale o Azure CLI (winget install Microsoft.AzureCLI) e entre com "az login" na conta do Azure for Students.

  .\criar-infra.ps1                      # cria (ou confere) tudo
  .\criar-infra.ps1 -ConfigurarGitHub    # tambem cria o login do GitHub Actions
  .\criar-infra.ps1 -TrocarChavesBelvo   # pede de novo as chaves da Belvo (sandbox -> producao, por exemplo)

Pode rodar de novo: o que ja existe e reaproveitado. Os valores gerados (senha do banco, chave dos segredos, token
do webhook) ficam em deploy\comercial\.env, fora do Git. As chaves da Belvo ficam so nos secrets do Container Apps.
#>
param(
    [string]$Local = 'brazilsouth',
    [string]$Grupo = 'pragfy-comercial',
    [string]$App = 'pragfy-api',
    [string]$Ambiente = 'pragfy-comercial',
    [string]$VersaoPostgres = '17',
    [string]$UrlBelvo = 'https://sandbox.belvo.com',
    [string]$Repositorio = 'Diego-PMelo/PragFY',
    [string]$Email,
    [switch]$ConfigurarGitHub,
    [switch]$TrocarChavesBelvo
)

$ErrorActionPreference = 'Stop'
$arquivoEnv = Join-Path $PSScriptRoot '.env'
$temporaria = Join-Path ([IO.Path]::GetTempPath()) ("pragfy-infra-" + [Guid]::NewGuid().ToString('N'))

function Stop-ComErro([string]$Mensagem) {
    Write-Host ''
    Write-Host $Mensagem -ForegroundColor Red
    if (Test-Path $temporaria) { Remove-Item $temporaria -Recurse -Force }
    exit 1
}

function Write-Passo([string]$Texto) {
    Write-Host ''
    Write-Host "== $Texto" -ForegroundColor Cyan
}

# Roda o az e para no primeiro erro. A mensagem mostra so o comando (os argumentos podem ter senhas).
function Invoke-Az {
    $saida = & az @args
    if ($LASTEXITCODE -ne 0) { Stop-ComErro "O comando 'az $($args[0]) $($args[1]) $($args[2])' falhou (veja a mensagem acima)." }
    return $saida
}

# So confere se o comando funciona (para saber se um recurso ja existe). No PowerShell 5.1, o erro do az redirecionado
# vira uma excecao com ErrorActionPreference = Stop; aqui ele so e descartado.
function Test-Az {
    $ErrorActionPreference = 'Continue'
    & az @args 2>&1 | Out-Null
    return $LASTEXITCODE -eq 0
}

# Saida do az (vazia se ele falhar), sem parar o script
function Get-AzOuVazio {
    $ErrorActionPreference = 'Continue'
    $saida = & az @args 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    return $saida
}

function New-Aleatorio([int]$Tamanho) {
    $letras = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] $Tamanho
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    -join ($bytes | ForEach-Object { $letras[$_ % $letras.Length] })
}

# 32 bytes aleatorios em Base64: a chave AES-256 dos segredos das contas (a mesma ideia do configurar.ps1 da Pessoal)
function New-ChaveDeSegredos {
    $bytes = New-Object byte[] 32
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    [Convert]::ToBase64String($bytes)
}

# Valores gerados uma vez e guardados no .env (fora do Git), para o script poder rodar de novo
$valores = [ordered]@{}
if (Test-Path $arquivoEnv) {
    foreach ($linha in Get-Content $arquivoEnv) {
        if ($linha -match '^\s*([A-Z_]+)=(.*)$') { $valores[$Matches[1]] = $Matches[2] }
    }
}

function Get-Valor([string]$Nome, [scriptblock]$Gerar) {
    if (-not $valores[$Nome]) {
        $valores[$Nome] = & $Gerar
        $texto = ($valores.Keys | ForEach-Object { "$_=$($valores[$_])" }) -join "`n"
        [IO.File]::WriteAllText($arquivoEnv, $texto + "`n", (New-Object System.Text.UTF8Encoding $false))
    }
    return $valores[$Nome]
}

# Um arquivo temporario por valor: o az le com @arquivo, sem passar o valor pela linha de comando
# (senhas com & ou ^ quebrariam no az.cmd do Windows)
function New-ArquivoTemporario([string]$Nome, [string]$Conteudo) {
    if (-not (Test-Path $temporaria)) { New-Item -ItemType Directory $temporaria | Out-Null }
    $caminho = Join-Path $temporaria $Nome
    [IO.File]::WriteAllText($caminho, $Conteudo, (New-Object System.Text.UTF8Encoding $false))
    return $caminho
}

function ConvertFrom-Seguro([Security.SecureString]$Valor) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Valor)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

# ---------------------------------------------------------------------------------------------------------------------
Write-Passo 'Conferindo o Azure CLI'
if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    Stop-ComErro 'O Azure CLI nao esta instalado. Instale com: winget install Microsoft.AzureCLI (e abra um terminal novo).'
}
if (-not (Test-Az account show)) { Stop-ComErro 'Entre na conta do Azure for Students antes: az login' }
$assinatura = Invoke-Az account show --query '{nome:name, id:id, tenant:tenantId, usuario:user.name}' -o json | ConvertFrom-Json
Write-Host "Assinatura: $($assinatura.nome) ($($assinatura.id))"
$resposta = Read-Host "Criar a edicao Comercial nesta assinatura, em $($Local)? (s/N)"
if ($resposta -notmatch '^[sS]') { Stop-ComErro 'Nada foi criado.' }

Invoke-Az extension add --name containerapp --upgrade --only-show-errors -o none
foreach ($provedor in 'Microsoft.App', 'Microsoft.OperationalInsights', 'Microsoft.DBforPostgreSQL') {
    Invoke-Az provider register --namespace $provedor --wait -o none
}

Write-Passo "Grupo de recursos $Grupo"
Invoke-Az group create -n $Grupo -l $Local -o none

# ---------------------------------------------------------------------------------------------------------------------
$servidor = Get-Valor 'POSTGRES_SERVIDOR' { "pragfy-comercial-$((New-Aleatorio 6).ToLower())" }
$senhaBanco = Get-Valor 'POSTGRES_SENHA' { New-Aleatorio 32 }
Write-Passo "PostgreSQL $servidor (B1MS, gratis por 12 meses; leva uns minutos na primeira vez)"
if (-not (Test-Az postgres flexible-server show -g $Grupo -n $servidor)) {
    # --public-access 0.0.0.0: so servicos do Azure alcancam o banco (rede privada custaria). Senha forte e TLS obrigatorio.
    Invoke-Az postgres flexible-server create -g $Grupo -n $servidor -l $Local `
        --tier Burstable --sku-name Standard_B1ms --storage-size 32 --storage-auto-grow Disabled `
        --version $VersaoPostgres --backup-retention 7 `
        --admin-user pragfy --admin-password $senhaBanco --public-access 0.0.0.0 --yes -o none
}
if (-not (Test-Az postgres flexible-server db show -g $Grupo -s $servidor -n pragfy)) {
    Invoke-Az postgres flexible-server db create -g $Grupo -s $servidor -n pragfy -o none
}
$conexaoBanco = "Host=$servidor.postgres.database.azure.com;Database=pragfy;Username=pragfy;Password=$senhaBanco;SSL Mode=Require"

# ---------------------------------------------------------------------------------------------------------------------
Write-Passo "Container Apps: ambiente $Ambiente e app $App (0 a 1 replica, 0,25 vCPU, 0,5 GiB)"
if (-not (Test-Az containerapp env show -g $Grupo -n $Ambiente)) {
    # Sem Log Analytics (cobranca por GB): os logs ao vivo continuam em "az containerapp logs show --follow"
    Invoke-Az containerapp env create -g $Grupo -n $Ambiente -l $Local --logs-destination none -o none
}
if (-not (Test-Az containerapp show -g $Grupo -n $App)) {
    # Imagem provisoria: a da API entra no primeiro deploy (workflow deploy-comercial ou publicar.ps1)
    Invoke-Az containerapp create -g $Grupo -n $App --environment $Ambiente `
        --image mcr.microsoft.com/k8se/quickstart:latest --target-port 8080 --ingress external `
        --min-replicas 0 --max-replicas 1 --cpu 0.25 --memory 0.5Gi -o none
}
$fqdn = Invoke-Az containerapp show -g $Grupo -n $App --query properties.configuration.ingress.fqdn -o tsv

Write-Passo 'Segredos do app'
$chaveSegredos = Get-Valor 'CHAVE_SEGREDOS' { New-ChaveDeSegredos }
$tokenWebhook = Get-Valor 'BELVO_TOKEN_WEBHOOK' { New-Aleatorio 40 }
$segredos = [ordered]@{ 'banco' = $conexaoBanco; 'segredos-chave' = $chaveSegredos; 'belvo-webhook' = $tokenWebhook }

$existentes = @(Invoke-Az containerapp secret list -g $Grupo -n $App --query '[].name' -o tsv)
$temBelvo = $existentes -contains 'belvo-id'
if ($TrocarChavesBelvo -or -not $temBelvo) {
    Write-Host 'Chaves da Belvo (Dashboard da Belvo > Developers > API keys). Enter vazio pula: a API sobe sem Open Finance.'
    $idBelvo = Read-Host 'Secret ID'
    if ($idBelvo) {
        $segredos['belvo-id'] = $idBelvo.Trim()
        $segredos['belvo-senha'] = (ConvertFrom-Seguro (Read-Host 'Secret password' -AsSecureString)).Trim()
        $temBelvo = $true
    }
}
$arquivos = @()
foreach ($nome in $segredos.Keys) { $arquivos += '@' + (New-ArquivoTemporario "$nome.txt" "$nome=$($segredos[$nome])") }
Invoke-Az containerapp secret set -g $Grupo -n $App --secrets @arquivos -o none
Remove-Item $temporaria -Recurse -Force

Write-Passo 'Configuracao do app'
$variaveis = @(
    'ASPNETCORE_ENVIRONMENT=Production',
    'TZ=America/Sao_Paulo',
    'PragFy__Edicao=Comercial',
    'FeatureManagement__CadastroAberto=true',
    'FeatureManagement__ConexaoPorWidget=true',
    'Banco__AplicarMigrations=true',
    'ConnectionStrings__pragfydb=secretref:banco',
    'Segredos__Chave=secretref:segredos-chave',
    'Belvo__TokenWebhook=secretref:belvo-webhook',
    "Belvo__UrlBase=$UrlBelvo",
    "Belvo__UrlPublica=https://$fqdn",
    'OTEL_SERVICE_NAME=pragfy-api'
)
if ($temBelvo) { $variaveis += 'Belvo__SecretId=secretref:belvo-id', 'Belvo__SecretPassword=secretref:belvo-senha' }
Invoke-Az containerapp update -g $Grupo -n $App --min-replicas 0 --max-replicas 1 --set-env-vars @variaveis -o none

# ---------------------------------------------------------------------------------------------------------------------
Write-Passo 'Alerta de orcamento de US$ 1'
if (-not $Email) { $Email = $assinatura.usuario }
$inicioDoMes = (Get-Date -Day 1).ToString('yyyy-MM-01T00:00:00Z')
$orcamento = @{
    properties = @{
        category = 'Cost'; amount = 1; timeGrain = 'Monthly'; timePeriod = @{ startDate = $inicioDoMes }
        notifications = @{
            gasto = @{ enabled = $true; operator = 'GreaterThan'; threshold = 1; thresholdType = 'Actual'; contactEmails = @($Email) }
            previsto = @{ enabled = $true; operator = 'GreaterThan'; threshold = 100; thresholdType = 'Forecasted'; contactEmails = @($Email) }
        }
    }
} | ConvertTo-Json -Depth 6
$corpo = New-ArquivoTemporario 'orcamento.json' $orcamento
$url = "https://management.azure.com/subscriptions/$($assinatura.id)/providers/Microsoft.Consumption/budgets/pragfy-1-dolar?api-version=2023-05-01"
if (Test-Az rest --method put --url $url --body "@$corpo") {
    Write-Host "Alerta criado: qualquer gasto acima de 1% de US$ 1 avisa $Email."
} else {
    Write-Host 'A assinatura nao aceitou o orcamento pela API. Crie no portal: Cost Management > Budgets (US$ 1, mensal).' -ForegroundColor Yellow
}
Remove-Item $temporaria -Recurse -Force

# ---------------------------------------------------------------------------------------------------------------------
if ($ConfigurarGitHub) {
    Write-Passo 'Login do GitHub Actions no Azure (OIDC)'
    $nomeApp = 'pragfy-comercial-deploy'
    $clientId = Get-AzOuVazio ad app list --display-name $nomeApp --query '[0].appId' -o tsv
    if (-not $clientId) { $clientId = Invoke-Az ad app create --display-name $nomeApp --query appId -o tsv }
    if (-not (Test-Az ad sp show --id $clientId)) { Invoke-Az ad sp create --id $clientId -o none }

    $credenciais = Invoke-Az ad app federated-credential list --id $clientId --query "[?name=='github-comercial'] | length(@)" -o tsv
    if ($credenciais -eq '0') {
        # Vale para qualquer branch que publique no ambiente "comercial" do GitHub
        $federada = @{
            name = 'github-comercial'; issuer = 'https://token.actions.githubusercontent.com'
            subject = "repo:${Repositorio}:environment:comercial"; audiences = @('api://AzureADTokenExchange')
        } | ConvertTo-Json
        Invoke-Az ad app federated-credential create --id $clientId --parameters ('@' + (New-ArquivoTemporario 'federada.json' $federada)) -o none
        Remove-Item $temporaria -Recurse -Force
    }

    # Pode publicar so neste grupo de recursos
    $escopo = "/subscriptions/$($assinatura.id)/resourceGroups/$Grupo"
    $atribuida = Get-AzOuVazio role assignment list --assignee $clientId --scope $escopo --query '[0].id' -o tsv
    if (-not $atribuida) {
        Invoke-Az role assignment create --assignee $clientId --role Contributor --scope $escopo -o none
    }

    Write-Host ''
    Write-Host 'Agora, as variaveis do repositorio (nao sao segredos). Rode:' -ForegroundColor Green
    Write-Host "  gh variable set AZURE_CLIENT_ID --body $clientId --repo $Repositorio"
    Write-Host "  gh variable set AZURE_TENANT_ID --body $($assinatura.tenant) --repo $Repositorio"
    Write-Host "  gh variable set AZURE_SUBSCRIPTION_ID --body $($assinatura.id) --repo $Repositorio"
    Write-Host "  gh variable set AZURE_RESOURCE_GROUP --body $Grupo --repo $Repositorio"
    Write-Host "  gh variable set AZURE_CONTAINER_APP --body $App --repo $Repositorio"
}

# ---------------------------------------------------------------------------------------------------------------------
Write-Host ''
Write-Host 'Pronto.' -ForegroundColor Green
Write-Host "API:      https://$fqdn  (a primeira chamada depois de um tempo parada leva alguns segundos)"
Write-Host "Webhook:  https://$fqdn/api/webhooks/belvo"
Write-Host "          No Dashboard da Belvo, cadastre essa URL com o header Authorization = BELVO_TOKEN_WEBHOOK do $arquivoEnv"
Write-Host 'App:      no apps\mobile, aponte o ambiente preview do EAS para a API:'
Write-Host "          npx eas-cli env:create --environment preview --name EXPO_PUBLIC_API_URL --value https://$fqdn --visibility plaintext"
if (-not $temBelvo) {
    Write-Host 'Sem as chaves da Belvo: rode de novo com -TrocarChavesBelvo quando tiver.' -ForegroundColor Yellow
}
Write-Host 'Proximo passo: o primeiro deploy da API (workflow deploy-comercial ou .\publicar.ps1). Veja o LEIA-ME.md.'
