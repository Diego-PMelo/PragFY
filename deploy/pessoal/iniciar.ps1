# Sobe todo o ambiente da edicao Pessoal no PC, na ordem certa:
#   1. Docker Desktop (abre e espera ficar pronto)
#   2. .env (cria com o configurar.ps1 se ainda nao existir)
#   3. Banco, API e painel (docker compose up -d --build)
#   4. Espera a API responder em /health
#   5. Publica a API no Tailscale (tailscale serve), se o Tailscale estiver instalado
#   6. Abre o app no Expo Go (npm run celular) numa janela separada, para testar no celular
#
# Pode rodar quantas vezes quiser: o que ja esta no ar continua no ar.
# O jeito mais facil e dar dois cliques no iniciar.cmd, nesta mesma pasta.
#
#   .\iniciar.ps1             sobe tudo, recompilando a API se o codigo mudou
#   .\iniciar.ps1 -SemBuild   sobe sem recompilar (mais rapido)
#   .\iniciar.ps1 -SemCelular nao abre o Expo Go

param(
    [switch]$SemBuild,
    [switch]$SemCelular
)

$pasta = $PSScriptRoot
$porta = 5090

function Write-Passo([string]$Texto) { Write-Host ""; Write-Host "==> $Texto" -ForegroundColor Cyan }
function Write-Ok([string]$Texto) { Write-Host "    OK: $Texto" -ForegroundColor Green }
function Write-Aviso([string]$Texto) { Write-Host "    AVISO: $Texto" -ForegroundColor Yellow }
function Stop-ComErro([string]$Texto) {
    Write-Host ""
    Write-Host "ERRO: $Texto" -ForegroundColor Red
    exit 1
}

function Test-Docker {
    docker info *> $null
    return ($LASTEXITCODE -eq 0)
}

# ---------------------------------------------------------------- 1. Docker
Write-Passo "1/6 Docker Desktop"
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Stop-ComErro "O Docker nao esta instalado. Instale o Docker Desktop: https://www.docker.com/products/docker-desktop/"
}
if (Test-Docker) {
    Write-Ok "o Docker ja esta rodando."
} else {
    $exe = Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'
    if (-not (Test-Path $exe)) { Stop-ComErro "Nao achei o Docker Desktop em $exe. Abra-o manualmente e rode de novo." }
    Write-Host "    Abrindo o Docker Desktop e esperando ele ficar pronto (pode levar 1 ou 2 minutos)..."
    Start-Process $exe
    # Se o Docker Desktop ja estava aberto mas com o motor travado (erro 500), abrir de novo nao resolve:
    # depois de 2 minutos sem resposta, ele e reiniciado uma vez.
    $reiniciarEm = (Get-Date).AddMinutes(2)
    $limite = (Get-Date).AddMinutes(6)
    $reiniciado = $false
    while (-not (Test-Docker)) {
        if ((Get-Date) -gt $limite) { Stop-ComErro "O Docker Desktop nao ficou pronto. Reinicie o PC ou o Docker Desktop (icone perto do relogio > Restart) e rode de novo." }
        if (-not $reiniciado -and (Get-Date) -gt $reiniciarEm) {
            Write-Host "    O Docker nao respondeu; reiniciando o Docker Desktop..."
            docker desktop restart *> $null
            $reiniciado = $true
        }
        Start-Sleep -Seconds 3
    }
    Write-Ok "o Docker esta pronto."
}

# ---------------------------------------------------------------- 2. .env
Write-Passo "2/6 Configuracao (.env)"
$env_ = Join-Path $pasta '.env'
if (-not (Test-Path $env_)) {
    & (Join-Path $pasta 'configurar.ps1')
    if (-not (Test-Path $env_)) { Stop-ComErro "Nao consegui criar o .env." }
}
$valores = @{}
foreach ($linha in Get-Content $env_) {
    if ($linha -match '^([A-Z_]+)=(.*)$') { $valores[$Matches[1]] = $Matches[2].Trim() }
}
if (-not $valores['POSTGRES_PASSWORD']) { Stop-ComErro "POSTGRES_PASSWORD esta vazio no .env. Apague o .env e rode de novo para gerar outro." }
Write-Ok ".env encontrado."
# Um .env de antes das credenciais por conta: cria a chave que criptografa o Client Secret de cada conta
if (-not $valores['CHAVE_SEGREDOS']) {
    $bytes = New-Object byte[] 32
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $chave = [Convert]::ToBase64String($bytes)
    $texto = [System.IO.File]::ReadAllText($env_)
    if ($texto -match '(?m)^CHAVE_SEGREDOS=.*$') {
        $texto = $texto -replace '(?m)^CHAVE_SEGREDOS=.*$', "CHAVE_SEGREDOS=$chave"
    } else {
        if (-not $texto.EndsWith("`n")) { $texto += "`r`n" }
        $texto += "`r`n# Criptografa o Client Secret do Meu Pluggy de cada conta. Guarde junto com o backup do banco.`r`nCHAVE_SEGREDOS=$chave`r`n"
    }
    [System.IO.File]::WriteAllText($env_, $texto, (New-Object System.Text.UTF8Encoding $false))
    $valores['CHAVE_SEGREDOS'] = $chave
    Write-Ok "CHAVE_SEGREDOS criada no .env (guarde o .env junto com os backups)."
}
if (-not $valores['PLUGGY_CLIENT_ID'] -or -not $valores['PLUGGY_CLIENT_SECRET']) {
    Write-Aviso "PLUGGY_CLIENT_ID ou PLUGGY_CLIENT_SECRET vazio: so as contas que cadastrarem as proprias credenciais no app vao sincronizar."
}
if (-not $valores['ANTHROPIC_API_KEY']) {
    Write-Aviso "ANTHROPIC_API_KEY vazio: o app funciona, mas sem a IA."
}

# ---------------------------------------------------------------- 3. Compose
Write-Passo "3/6 Banco, API e painel (Docker Compose)"
# A imagem e compilada a partir desta pasta: fora da main, a Pessoal receberia codigo ainda em desenvolvimento
if (-not $SemBuild -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $branch = (git -C $pasta rev-parse --abbrev-ref HEAD 2>$null)
    if ($LASTEXITCODE -eq 0 -and $branch -and $branch -ne 'main') {
        Write-Aviso "A pasta esta na branch '$branch', nao na main. A API da Pessoal seria compilada com esse codigo."
        $resposta = Read-Host "    Continuar mesmo assim? (s/N)"
        if ($resposta -notmatch '^[sS]') { Stop-ComErro "Cancelado. Rode 'git checkout main' e depois o iniciar.cmd de novo." }
    }
}
Push-Location $pasta
try {
    if ($SemBuild) {
        docker compose up -d
    } else {
        Write-Host "    Na primeira vez a imagem da API e compilada: pode levar alguns minutos."
        docker compose up -d --build
    }
    $codigo = $LASTEXITCODE
} finally {
    Pop-Location
}
if ($codigo -ne 0) { Stop-ComErro "O docker compose falhou (codigo $codigo). Veja as mensagens acima." }
Write-Ok "containers no ar."

# ---------------------------------------------------------------- 4. Health
Write-Passo "4/6 Esperando a API responder"
$url = "http://localhost:$porta/health"
$limite = (Get-Date).AddMinutes(3)
$saudavel = $false
while ((Get-Date) -lt $limite) {
    try {
        $resposta = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5
        if ($resposta.StatusCode -eq 200) { $saudavel = $true; break }
    } catch { }
    Start-Sleep -Seconds 3
}
if (-not $saudavel) {
    Stop-ComErro "A API nao respondeu em $url em 3 minutos. Veja os logs com: docker compose -f `"$pasta\compose.yaml`" logs api"
}
Write-Ok "a API esta no ar em http://localhost:$porta"

# ---------------------------------------------------------------- 5. Tailscale
Write-Passo "5/6 Acesso pelo celular (Tailscale)"
$tailscale = (Get-Command tailscale -ErrorAction SilentlyContinue).Source
if (-not $tailscale) {
    $candidato = Join-Path $env:ProgramFiles 'Tailscale\tailscale.exe'
    if (Test-Path $candidato) { $tailscale = $candidato }
}
$enderecoCelular = $null
if (-not $tailscale) {
    Write-Aviso "o Tailscale nao esta instalado. Sem ele, o celular nao chega na API."
    Write-Host "    Instale em https://tailscale.com/download/windows, entre na conta e rode este script de novo."
} else {
    $status = $null
    try { $status = (& $tailscale status --json 2>$null | Out-String) | ConvertFrom-Json } catch { }
    if (-not $status -or $status.BackendState -ne 'Running') {
        Write-Aviso "o Tailscale esta instalado, mas desconectado. Abra o Tailscale, entre na conta e rode este script de novo."
    } else {
        $servindo = (& $tailscale serve status 2>$null | Out-String)
        if ($servindo -match ":$porta") {
            Write-Ok "a API ja esta publicada no Tailscale."
        } else {
            Write-Host "    Publicando a API na sua rede do Tailscale..."
            Write-Host "    (se aparecer um link para habilitar o Serve, abra, aprove e rode este script de novo)"
            & $tailscale serve --bg $porta
            if ($LASTEXITCODE -ne 0) {
                Write-Aviso "o tailscale serve falhou. Confira MagicDNS e HTTPS Certificates em https://login.tailscale.com/admin/dns"
            }
        }
        if ($status.Self.DNSName) { $enderecoCelular = "https://" + $status.Self.DNSName.TrimEnd('.') }
    }
}

# ---------------------------------------------------------------- 6. Expo Go
Write-Passo "6/6 App no Expo Go (npm run celular)"
$app = Join-Path $pasta '..\..\apps\mobile' | Resolve-Path -ErrorAction SilentlyContinue
$expoAberto = $false
if ($SemCelular) {
    Write-Ok "pulado (-SemCelular)."
} elseif (-not $enderecoCelular) {
    Write-Aviso "sem o Tailscale conectado, o celular nao chega no PC. Conecte o Tailscale e rode de novo."
} elseif (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Write-Aviso "o Node.js nao esta instalado, entao o Expo Go nao foi aberto: https://nodejs.org"
} elseif (-not $app -or -not (Test-Path (Join-Path $app 'node_modules'))) {
    Write-Aviso "as dependencias do app nao estao instaladas. Rode 'npm install' em apps\mobile e rode de novo."
} elseif (Get-NetTCPConnection -LocalPort 8081 -State Listen -ErrorAction SilentlyContinue) {
    $expoAberto = $true
    Write-Ok "o Expo ja esta rodando (porta 8081)."
} else {
    # Janela propria: o Expo fica rodando enquanto voce testa; fechar a janela encerra o Expo
    Start-Process powershell -WorkingDirectory $app -ArgumentList '-NoExit', '-NoProfile', '-Command', "`$Host.UI.RawUI.WindowTitle = 'PragFy - Expo Go'; npm run celular"
    $expoAberto = $true
    Write-Ok "o Expo abriu numa janela separada. Leia o QR code de la com o Expo Go."
}

# ---------------------------------------------------------------- Resumo
Write-Host ""
Write-Host "================ PragFy no ar ================" -ForegroundColor Green
Write-Host "  API (neste PC):        http://localhost:$porta"
if ($enderecoCelular) {
    Write-Host "  API (celular):         $enderecoCelular"
    Write-Host "                         (teste no celular: $enderecoCelular/health)"
}
if ($expoAberto) {
    Write-Host "  Expo Go:               QR code na janela 'PragFy - Expo Go' (feche a janela para parar)"
}
Write-Host "  Painel de logs:        http://localhost:18888"
Write-Host "                         (token de login: docker compose -f `"$pasta\compose.yaml`" logs painel)"
Write-Host "  Para parar tudo:       docker compose -f `"$pasta\compose.yaml`" stop"
Write-Host "==============================================" -ForegroundColor Green
