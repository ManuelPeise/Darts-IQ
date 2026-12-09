<#
.SYNOPSIS
  Startet/stoppt die Darts-IQ Entwicklungsumgebung (MySQL + Mailpit) im Docker.
  Mit -App zusätzlich API und Web-Client als Container (werden dabei neu gebaut).
.EXAMPLE
  .\mysql.ps1           # starten (Standard)
  .\mysql.ps1 -App      # starten inkl. API + Web-Client (http://localhost:8080)
  .\mysql.ps1 stop      # stoppen
  .\mysql.ps1 logs      # Logs aller Container anzeigen
  .\mysql.ps1 shell     # mysql-Konsole öffnen
  .\mysql.ps1 reset     # Container + Daten löschen
#>
param(
    [ValidateSet("start", "stop", "restart", "status", "logs", "shell", "reset")]
    [string]$Action = "start",

    # Host-Port, falls 3306 belegt ist (z. B. 3307). Wird an docker compose durchgereicht.
    [int]$Port = 3306,

    # API und Web-Client mitstarten (Compose-Profil "app").
    [switch]$App
)

$ErrorActionPreference = "Stop"
$compose = Join-Path $PSScriptRoot "docker-compose.yml"
$container = "darts-iq-mysql"
$env:MYSQL_PORT = $Port
# Profil "app" bei stop/status/logs/reset immer einbeziehen, damit auch API/Web-Container erfasst werden.
$all = @("-f", $compose, "--profile", "app")

docker info *> $null
if ($LASTEXITCODE -ne 0) { Write-Error "Docker läuft nicht. Bitte Docker Desktop starten." }

switch ($Action) {
    "start" {
        $inUse = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
        $running = docker ps -q -f "name=^$container$"
        if ($inUse -and -not $running) {
            $proc = ($inUse | Select-Object -First 1).OwningProcess
            $name = (Get-Process -Id $proc -ErrorAction SilentlyContinue).ProcessName
            Write-Host "Port $Port ist bereits belegt (Prozess: $name, PID $proc)." -ForegroundColor Red
            Write-Host "Anderen Dienst/Container stoppen oder anderen Port nutzen: .\mysql.ps1 -Port 3307" -ForegroundColor Yellow
            exit 1
        }

        if ($App) { docker compose @all up -d --build } else { docker compose -f $compose up -d }
        if ($LASTEXITCODE -ne 0) {
            Write-Host "Container konnte nicht gestartet werden (siehe Fehler oben)." -ForegroundColor Red
            exit 1
        }

        Write-Host "Warte auf MySQL..." -NoNewline
        $health = ""
        for ($i = 0; $i -lt 60; $i++) {
            $health = docker inspect -f "{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}" $container 2>$null
            if ($health -eq "healthy" -or $health -eq "exited" -or $health -eq "dead") { break }
            Write-Host "." -NoNewline; Start-Sleep 2
        }
        Write-Host ""
        if ($health -eq "healthy") {
            Write-Host "MySQL bereit: server=localhost;port=$Port;database=darts_iq;user=root;password=root" -ForegroundColor Green
            Write-Host "Mailpit:      Web-UI http://localhost:8025  |  SMTP localhost:1025" -ForegroundColor Green
            if ($App) {
                Write-Host "Web-App:      http://localhost:8080  (API intern über /api)" -ForegroundColor Green
                Write-Host "API/Scalar:   http://localhost:5080/scalar  (Start dauert nach MySQL noch einige Sekunden)" -ForegroundColor Green
            }
        } else {
            Write-Warning "MySQL ist (noch) nicht bereit. Logs: .\mysql.ps1 logs"
        }
    }
    "stop"    { docker compose @all stop }
    "restart" { docker compose @all restart }
    "status"  { docker compose @all ps }
    "logs"    { docker compose @all logs -f }
    "shell"   { docker exec -it $container mysql -uroot -proot darts_iq }
    "reset"   {
        $ok = Read-Host "Container UND alle Daten löschen? (j/n)"
        if ($ok -eq "j") { docker compose @all down -v }
    }
}
