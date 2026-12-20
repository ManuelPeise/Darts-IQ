<#
.SYNOPSIS
  Deployt Darts-IQ neu im Docker und setzt dabei die Datenbank zurück (ALLE Daten gehen verloren).
  Erst wird gebaut, dann gelöscht: Schlägt der Build fehl, bleiben Container und Daten unverändert.
  Ohne Datenverlust neu deployen: .\mysql.ps1 -App
.EXAMPLE
  .\redeploy.ps1           # mit Rückfrage
  .\redeploy.ps1 -Force    # ohne Rückfrage
#>
param(
    # Rückfrage vor dem Löschen der Daten überspringen.
    [switch]$Force,

    # Host-Port für MySQL, falls 3306 belegt ist (wie in mysql.ps1).
    [int]$Port = 3306
)

$ErrorActionPreference = "Stop"
$compose = Join-Path $PSScriptRoot "docker-compose.yml"
$all = @("-f", $compose, "--profile", "app")
$env:MYSQL_PORT = $Port
$apiPort = if ($env:API_PORT) { $env:API_PORT } else { 5080 }

if (-not $Force) {
    $ok = Read-Host "Neu deployen und ALLE Daten der Datenbank löschen? (j/n)"
    if ($ok -ne "j") { Write-Host "Abgebrochen."; exit 0 }
}

Write-Host "1/3 Images bauen..." -ForegroundColor Cyan
docker compose @all build
if ($LASTEXITCODE -ne 0) {
    Write-Host "Build fehlgeschlagen. Container und Daten sind unverändert." -ForegroundColor Red
    exit 1
}

Write-Host "2/3 Container und Datenbank löschen..." -ForegroundColor Cyan
docker compose @all down -v
if ($LASTEXITCODE -ne 0) {
    Write-Host "Löschen fehlgeschlagen (siehe Fehler oben)." -ForegroundColor Red
    exit 1
}

Write-Host "3/3 Neu starten..." -ForegroundColor Cyan
$global:LASTEXITCODE = 0
& (Join-Path $PSScriptRoot "mysql.ps1") start -Port $Port -App
if ($LASTEXITCODE -ne 0) { exit 1 }

# Die API legt die Tabellen beim Start selbst an (Migrationen) und antwortet erst danach.
Write-Host "Warte auf die API..." -NoNewline
$ready = $false
for ($i = 0; $i -lt 60; $i++) {
    try {
        Invoke-WebRequest "http://localhost:$apiPort/openapi/v1.json" -UseBasicParsing -TimeoutSec 5 | Out-Null
        $ready = $true
        break
    } catch {
        Write-Host "." -NoNewline
        Start-Sleep 2
    }
}
Write-Host ""

if (-not $ready) {
    Write-Host "Die API antwortet nicht. Logs: docker logs darts-iq-api --tail 50" -ForegroundColor Red
    exit 1
}
Write-Host "Fertig: Darts-IQ läuft mit leerer Datenbank." -ForegroundColor Green
Write-Host "Benutzer, Board und Kamera müssen neu angelegt bzw. gekoppelt werden." -ForegroundColor Yellow
