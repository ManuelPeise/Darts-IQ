<#
.SYNOPSIS
  Lokale CVAT-Instanz (Computer Vision Annotation Tool) im Docker zum Markieren der DartVision-Testbilder.
  Die Bilder aus sources\dartvision\DartVision werden schreibgeschützt als "Share" eingebunden
  (beim Anlegen einer Aufgabe unter "Connected file share" auswählbar, kein Upload nötig).
.EXAMPLE
  .\cvat.ps1 install    # CVAT-Quellen (feste Version) herunterladen
  .\cvat.ps1 start      # starten -> http://localhost:8090
  .\cvat.ps1 admin      # Administrator-Konto anlegen (einmalig)
  .\cvat.ps1 status     # Container anzeigen
  .\cvat.ps1 logs       # Logs des CVAT-Servers
  .\cvat.ps1 stop       # stoppen (Daten bleiben erhalten)
  .\cvat.ps1 update     # auf die in $Version eingetragene Version wechseln
  .\cvat.ps1 reset      # Container UND alle CVAT-Daten (Aufgaben, Markierungen) löschen
#>
param(
    [ValidateSet("install", "start", "stop", "restart", "status", "logs", "admin", "update", "reset")]
    [string]$Action = "start",

    # Host-Port der Weboberfläche (8080 ist durch mysql.ps1 -App belegt)
    [int]$Port = 8090,

    # Ablage der CVAT-Quellen (außerhalb des Repos)
    [string]$InstallDir = (Join-Path $PSScriptRoot "..\..\..\cvat"),

    # Ordner mit den Bildern, der in CVAT als Share erscheint
    [string]$ShareDir = (Join-Path $PSScriptRoot "..\..\sources\dartvision\DartVision")
)

$ErrorActionPreference = "Stop"
# Feste, geprüfte CVAT-Version (Releases: https://github.com/cvat-ai/cvat/releases)
$Version = "v2.86.0"
$InstallDir = [System.IO.Path]::GetFullPath($InstallDir)
$ShareDir = [System.IO.Path]::GetFullPath($ShareDir)
$override = Join-Path $InstallDir "docker-compose.override.yml"

function Assert-Docker {
    docker info *> $null
    if ($LASTEXITCODE -ne 0) { throw "Docker läuft nicht. Bitte Docker Desktop starten." }
}

function Assert-Installed {
    if (-not (Test-Path (Join-Path $InstallDir "docker-compose.yml"))) {
        throw "CVAT ist nicht installiert. Zuerst: .\cvat.ps1 install"
    }
}

# Override: Port und Share-Ordner. Wird bei jedem Start neu geschrieben (Pfade/Port können sich ändern).
function Write-Override {
    if (-not (Test-Path $ShareDir)) { throw "Bilderordner nicht gefunden: $ShareDir" }
    $share = $ShareDir.Replace('\', '/')
    $services = @("cvat_server", "cvat_worker_utils", "cvat_worker_import", "cvat_worker_export",
        "cvat_worker_annotation", "cvat_worker_chunks", "cvat_worker_consensus", "cvat_worker_quality_reports")
    $existing = docker compose -f (Join-Path $InstallDir "docker-compose.yml") config --services
    $lines = @("# Automatisch erzeugt von scripts/cvat/cvat.ps1 - nicht von Hand ändern", "services:")
    foreach ($s in $services) {
        if ($existing -contains $s) {
            $lines += "  ${s}:"
            $lines += "    volumes:"
            $lines += "      - `"${share}:/home/django/share:ro`""
        }
    }
    $lines += "  traefik:"
    $lines += "    ports: !override"
    $lines += "      - `"${Port}:8080`""
    # UTF-8 ohne BOM (docker compose liest YAML mit BOM nicht zuverlässig)
    [System.IO.File]::WriteAllLines($override, [string[]]$lines)
}

function Invoke-Compose([string[]]$CmdArgs) {
    Push-Location $InstallDir
    try {
        $env:CVAT_HOST = "localhost"
        docker compose -f docker-compose.yml -f docker-compose.override.yml @CmdArgs
        if ($LASTEXITCODE -ne 0) { throw "docker compose $($CmdArgs -join ' ') ist fehlgeschlagen." }
    } finally { Pop-Location }
}

Assert-Docker

switch ($Action) {
    "install" {
        if (Test-Path (Join-Path $InstallDir "docker-compose.yml")) {
            Write-Host "CVAT ist bereits installiert in $InstallDir (Version wechseln: .\cvat.ps1 update)"
            return
        }
        git clone --depth 1 --branch $Version https://github.com/cvat-ai/cvat.git $InstallDir
        if ($LASTEXITCODE -ne 0) { throw "Herunterladen fehlgeschlagen." }
        Write-Host "CVAT $Version installiert in $InstallDir. Weiter mit: .\cvat.ps1 start"
    }
    "start" {
        Assert-Installed
        $inUse = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue
        $running = docker ps -q -f "name=^traefik$"
        if ($inUse -and -not $running) {
            throw "Port $Port ist belegt. Anderen Port wählen, z. B. .\cvat.ps1 start -Port 8091"
        }
        Write-Override
        Invoke-Compose @("up", "-d")
        Write-Host ""
        Write-Host "CVAT läuft: http://localhost:$Port"
        Write-Host "Bilder-Share: $ShareDir"
        Write-Host "Beim ersten Start einmalig: .\cvat.ps1 admin"
    }
    "stop" { Assert-Installed; Write-Override; Invoke-Compose @("stop") }
    "restart" { Assert-Installed; Write-Override; Invoke-Compose @("down"); Invoke-Compose @("up", "-d") }
    "status" { Assert-Installed; Write-Override; Invoke-Compose @("ps") }
    "logs" { Assert-Installed; Write-Override; Invoke-Compose @("logs", "-f", "--tail", "200", "cvat_server") }
    "admin" {
        Write-Host "Administrator-Konto anlegen (Benutzername, E-Mail, Passwort werden abgefragt):"
        docker exec -it cvat_server bash -ic "python3 ~/manage.py createsuperuser"
    }
    "update" {
        Assert-Installed
        Write-Override
        Invoke-Compose @("down")
        Push-Location $InstallDir
        try {
            git fetch --depth 1 origin tag $Version
            git checkout $Version
            if ($LASTEXITCODE -ne 0) { throw "Wechsel auf $Version fehlgeschlagen." }
        } finally { Pop-Location }
        Write-Override
        Invoke-Compose @("up", "-d")
        Write-Host "CVAT auf $Version aktualisiert."
    }
    "reset" {
        Assert-Installed
        $answer = Read-Host "Alle CVAT-Daten (Aufgaben und Markierungen) werden gelöscht. Fortfahren? (ja/nein)"
        if ($answer -ne "ja") { Write-Host "Abgebrochen."; return }
        Write-Override
        Invoke-Compose @("down", "-v")
    }
}
