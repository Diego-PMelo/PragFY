# Backup do banco da edicao Pessoal (pg_dump no formato custom) e limpeza dos antigos.
#
#   .\backup.ps1                                   # salva em %USERPROFILE%\PragFy\backups e mantem os 14 mais novos
#   .\backup.ps1 -Pasta D:\Backups\PragFy -Manter 30
#
# Para restaurar: .\restaurar.ps1 -Arquivo <caminho do .dump> -Confirmar

param(
    [string]$Pasta = (Join-Path $env:USERPROFILE 'PragFy\backups'),
    [int]$Manter = 14
)

# O docker escreve o progresso no stderr: os erros sao conferidos pelo $LASTEXITCODE, nao pelo ErrorActionPreference
$compose = Join-Path $PSScriptRoot 'compose.yaml'
New-Item -ItemType Directory -Force -Path $Pasta | Out-Null

$nome = 'pragfy-{0:yyyy-MM-dd_HHmmss}.dump' -f (Get-Date)
$destino = Join-Path $Pasta $nome

# O dump e gerado dentro do container e copiado depois: redirecionar a saida binaria pelo PowerShell corromperia o arquivo
docker compose -f $compose exec -T postgres pg_dump -U pragfy -d pragfy -Fc -f /tmp/pragfy.dump
if ($LASTEXITCODE -ne 0) { throw 'pg_dump falhou. O PragFy esta rodando (docker compose ps)?' }
docker compose -f $compose cp postgres:/tmp/pragfy.dump $destino
if ($LASTEXITCODE -ne 0) { throw 'Nao foi possivel copiar o backup do container.' }
docker compose -f $compose exec -T postgres rm -f /tmp/pragfy.dump | Out-Null

$tamanho = [math]::Round((Get-Item $destino).Length / 1KB)
Write-Host "Backup salvo: $destino ($tamanho KB)"

Get-ChildItem -Path $Pasta -Filter 'pragfy-*.dump' |
    Sort-Object LastWriteTime -Descending |
    Select-Object -Skip $Manter |
    ForEach-Object { Remove-Item $_.FullName; Write-Host "Removido (antigo): $($_.Name)" }
