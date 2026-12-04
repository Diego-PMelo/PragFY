# Cria o .env da edicao Pessoal a partir do .env.exemplo, com senha do banco e token de
# configuracao inicial aleatorios. Nao sobrescreve um .env que ja exista.
#
#   .\configurar.ps1
#
# Depois, abra o .env e preencha as chaves do Meu Pluggy e da Claude API.

$ErrorActionPreference = 'Stop'
$env_ = Join-Path $PSScriptRoot '.env'
$exemplo = Join-Path $PSScriptRoot '.env.exemplo'

if (Test-Path $env_) {
    Write-Host "O .env ja existe em $env_ e nao foi alterado."
    exit 0
}

function New-Aleatorio([int]$Tamanho) {
    $letras = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] $Tamanho
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    -join ($bytes | ForEach-Object { $letras[$_ % $letras.Length] })
}

# 32 bytes aleatorios em Base64: a chave AES-256 dos segredos das contas
function New-ChaveDeSegredos {
    $bytes = New-Object byte[] 32
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    [Convert]::ToBase64String($bytes)
}

$senha = New-Aleatorio 32
$token = New-Aleatorio 24
$chave = New-ChaveDeSegredos

$conteudo = (Get-Content $exemplo -Raw) `
    -replace '(?m)^POSTGRES_PASSWORD=.*$', "POSTGRES_PASSWORD=$senha" `
    -replace '(?m)^TOKEN_CONFIGURACAO_INICIAL=.*$', "TOKEN_CONFIGURACAO_INICIAL=$token" `
    -replace '(?m)^CHAVE_SEGREDOS=.*$', "CHAVE_SEGREDOS=$chave"
[System.IO.File]::WriteAllText($env_, $conteudo, (New-Object System.Text.UTF8Encoding $false))

Write-Host "Criado: $env_"
Write-Host ""
Write-Host "Token de configuracao inicial (o app pede ao criar a conta do dono):"
Write-Host "  $token"
Write-Host ""
Write-Host "Proximo passo: abra o .env e preencha PLUGGY_CLIENT_ID, PLUGGY_CLIENT_SECRET e ANTHROPIC_API_KEY."
