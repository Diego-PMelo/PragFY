# Restaura um backup feito pelo backup.ps1. SUBSTITUI todos os dados atuais do banco.
#
#   .\restaurar.ps1 -Arquivo "$env:USERPROFILE\PragFy\backups\pragfy-2026-12-02_070000.dump" -Confirmar

param(
    [Parameter(Mandatory = $true)][string]$Arquivo,
    [switch]$Confirmar
)

# O docker escreve o progresso no stderr: os erros sao conferidos pelo $LASTEXITCODE, nao pelo ErrorActionPreference
$compose = Join-Path $PSScriptRoot 'compose.yaml'

if (-not (Test-Path $Arquivo)) { throw "Arquivo nao encontrado: $Arquivo" }
if (-not $Confirmar) {
    Write-Host 'A restauracao apaga os dados atuais do PragFy e coloca os do backup no lugar.'
    Write-Host 'Rode de novo com -Confirmar para seguir.'
    exit 1
}

# A API fica parada durante a restauracao, para nenhum job escrever no meio
docker compose -f $compose stop api
if ($LASTEXITCODE -ne 0) { throw 'Nao foi possivel parar a API. O PragFy esta rodando (docker compose ps)?' }
docker compose -f $compose cp $Arquivo postgres:/tmp/restaurar.dump
if ($LASTEXITCODE -ne 0) { docker compose -f $compose start api; throw 'Nao foi possivel copiar o backup para o container.' }
docker compose -f $compose exec -T postgres pg_restore -U pragfy -d pragfy --clean --if-exists --no-owner /tmp/restaurar.dump
$codigo = $LASTEXITCODE
docker compose -f $compose exec -T postgres rm -f /tmp/restaurar.dump | Out-Null
docker compose -f $compose start api

if ($codigo -ne 0) { throw "pg_restore terminou com codigo $codigo. Veja as mensagens acima." }
Write-Host "Restaurado: $Arquivo"
