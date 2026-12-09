<#
.SYNOPSIS
  Startet/stoppt die Darts-IQ Entwicklungsumgebung (MySQL + Mailpit + SeaweedFS) im Docker.
.EXAMPLE
  .\mysql.ps1           # starten (Standard)
  .\mysql.ps1 stop      # stoppen
  .\mysql.ps1 logs      # Logs aller Container anzeigen
  .\mysql.ps1 shell     # mysql-Konsole öffnen
  .\mysql.ps1 reset     # Container + Daten löschen
#>
param(
    [ValidateSet("start", "stop", "restart", "status", "logs", "shell", "reset")]
    [string]$Action = "start",

    # Host-Port, falls 3306 belegt ist (z. B. 3307). Wird an docker compose durchgereicht.
    [int]$Port = 3306
)

$ErrorActionPreference = "Stop"
$compose = Join-Path $PSScriptRoot "docker-compose.yml"
$container = "darts-iq-mysql"
$env:MYSQL_PORT = $Port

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

        docker compose -f $compose up -d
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
            Write-Host "SeaweedFS:    S3-API http://localhost:8333  |  Filer-UI http://localhost:8888  (Bucket: darts-iq)" -ForegroundColor Green
        } else {
            Write-Warning "MySQL ist (noch) nicht bereit. Logs: .\mysql.ps1 logs"
        }
    }
    "stop"    { docker compose -f $compose stop }
    "restart" { docker compose -f $compose restart }
    "status"  { docker compose -f $compose ps }
    "logs"    { docker compose -f $compose logs -f }
    "shell"   { docker exec -it $container mysql -uroot -proot darts_iq }
    "reset"   {
        $ok = Read-Host "Container UND alle Daten löschen? (j/n)"
        if ($ok -eq "j") { docker compose -f $compose down -v }
    }
}
