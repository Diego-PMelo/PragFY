<#
Publica a API da edicao Comercial a partir desta maquina, sem o GitHub Actions: constroi a imagem, envia para o
GitHub Container Registry (ghcr.io) e troca a imagem do app no Container Apps.

  .\publicar.ps1

Antes, uma vez:
  - az login (conta do Azure for Students) e o .\criar-infra.ps1 rodado;
  - docker login ghcr.io -u <seu usuario do GitHub>, com um token do GitHub (classic) com write:packages como senha.

Nao mexe na edicao Pessoal: a imagem tem outro nome (ghcr.io/...), e o Compose do deploy\pessoal nao e tocado.
#>
param(
    [string]$Grupo = 'pragfy-comercial',
    [string]$App = 'pragfy-api',
    [string]$Repositorio = 'Diego-PMelo/PragFY'
)

$ErrorActionPreference = 'Stop'

function Stop-ComErro([string]$Mensagem) {
    Write-Host ''
    Write-Host $Mensagem -ForegroundColor Red
    Pop-Location -ErrorAction SilentlyContinue
    exit 1
}

foreach ($ferramenta in 'az', 'docker', 'git') {
    if (-not (Get-Command $ferramenta -ErrorAction SilentlyContinue)) { Stop-ComErro "Falta o $ferramenta no PATH." }
}
$ErrorActionPreference = 'Continue'   # no PowerShell 5.1, o erro do az redirecionado pararia o script aqui
& az account show -o none 2>&1 | Out-Null
$logado = $LASTEXITCODE -eq 0
$ErrorActionPreference = 'Stop'
if (-not $logado) { Stop-ComErro 'Entre na conta do Azure antes: az login' }

$raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')
Push-Location $raiz

if (git status --porcelain) {
    Write-Host 'Ha mudancas nao commitadas: a imagem leva o que esta na pasta, nao o que esta no Git.' -ForegroundColor Yellow
    if ((Read-Host 'Publicar assim mesmo? (s/N)') -notmatch '^[sS]') { Stop-ComErro 'Nada foi publicado.' }
}

$dono = $Repositorio.Split('/')[0].ToLower()
$imagem = "ghcr.io/$dono/pragfy-api:local-$(git rev-parse --short HEAD)"

Write-Host "== Construindo $imagem" -ForegroundColor Cyan
docker build -f src/PragFy.Api/Dockerfile -t $imagem --label "org.opencontainers.image.source=https://github.com/$Repositorio" .
if ($LASTEXITCODE -ne 0) { Stop-ComErro 'O build da imagem falhou.' }

Write-Host "== Enviando para o ghcr.io" -ForegroundColor Cyan
docker push $imagem
if ($LASTEXITCODE -ne 0) { Stop-ComErro 'O envio falhou. Entre no registro antes: docker login ghcr.io -u <usuario> (senha: token com write:packages).' }

Write-Host "== Atualizando o app $App" -ForegroundColor Cyan
az containerapp update -g $Grupo -n $App --image $imagem -o none
if ($LASTEXITCODE -ne 0) { Stop-ComErro 'O Container Apps recusou a imagem. Confira se o pacote pragfy-api esta publico no GitHub (LEIA-ME.md).' }

$fqdn = az containerapp show -g $Grupo -n $App --query properties.configuration.ingress.fqdn -o tsv
Pop-Location

# Acorda a API (escala ate zero) e confere se subiu
Write-Host "== Conferindo https://$fqdn/health" -ForegroundColor Cyan
for ($tentativa = 1; $tentativa -le 12; $tentativa++) {
    try {
        $r = Invoke-WebRequest "https://$fqdn/health" -UseBasicParsing -TimeoutSec 30
        if ($r.StatusCode -eq 200) { Write-Host "Publicado: https://$fqdn" -ForegroundColor Green; exit 0 }
    } catch { Start-Sleep -Seconds 10 }
}
Stop-ComErro "A API nao respondeu em /health. Veja os logs: az containerapp logs show -g $Grupo -n $App --follow"
