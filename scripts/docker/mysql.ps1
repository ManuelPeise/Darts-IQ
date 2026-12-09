<#
.SYNOPSIS
  Startet/stoppt die Darts-IQ MySQL-Datenbank im Docker.
.EXAMPLE
  .\mysql.ps1           # starten (Standard)
  .\mysql.ps1 stop      # stoppen
  .\mysql.ps1 logs      # Logs anzeigen
  .\mysql.ps1 shell     # mysql-Konsole öffnen
  .\mysql.ps1 reset     # Container + Daten löschen
#>
param(
    [ValidateSet("start", "stop", "restart", "status", "logs", "shell", "reset")]
    [string]$Action = "start"
)

$ErrorActionPreference = "Stop"
$compose = Join-Path $PSScriptRoot "docker-compose.yml"
$container = "darts-iq-mysql"

docker info *> $null
if ($LASTEXITCODE -ne 0) { Write-Error "Docker läuft nicht. Bitte Docker Desktop starten." }

switch ($Action) {
    "start" {
        docker compose -f $compose up -d
        Write-Host "Warte auf MySQL..." -NoNewline
        for ($i = 0; $i -lt 60; $i++) {
            $health = docker inspect -f "{{.State.Health.Status}}" $container 2>$null
            if ($health -eq "healthy") { break }
            Write-Host "." -NoNewline; Start-Sleep 2
        }
        Write-Host ""
        if ($health -eq "healthy") {
            Write-Host "MySQL bereit: server=localhost;port=3306;database=darts_iq;user=root;password=root" -ForegroundColor Green
        } else {
            Write-Warning "MySQL ist (noch) nicht bereit. Logs: .\mysql.ps1 logs"
        }
    }
    "stop"    { docker compose -f $compose stop }
    "restart" { docker compose -f $compose restart }
    "status"  { docker compose -f $compose ps }
    "logs"    { docker compose -f $compose logs -f mysql }
    "shell"   { docker exec -it $container mysql -uroot -proot darts_iq }
    "reset"   {
        $ok = Read-Host "Container UND alle Daten löschen? (j/n)"
        if ($ok -eq "j") { docker compose -f $compose down -v }
    }
}
