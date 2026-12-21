<#
.SYNOPSIS
    Legt in der lokalen CVAT-Instanz leere Aufgaben für eine Sammlung an: je Sitzung eine für den Trainings- und eine
    für den Testteil. Keine Vormarkierungen.

.DESCRIPTION
    - Bilder kommen aus dem Share (sources\dartvision\DartVision, schreibgeschützt eingebunden), nichts wird kopiert
      oder hochgeladen.
    - Die Aufteilung steht in sources\dartvision\tools\groundtruth\sessions.csv, z. B.
        20261220-203432;rechts;training/test;... Training img_0001-0238, Test ab img_0239 ...
      purpose "training" ohne Grenze = alle Bilder Training, "test" = alle Bilder Test.
    - Jede Aufgabe enthält die Kalibrierfotos der Sitzung (für den Import nötig, bleiben unmarkiert) und alle
      Fotos img_NNNN des jeweiligen Teils, auch solche ohne neuen Dart (Ziehen, leere Scheibe).
    - Labels wie bisher: tip (Punkt; visibility sichtbar/teilweise/verdeckt, dart_set) und axis (Linie).
      Mit -ProjectId kommen die Aufgaben stattdessen in ein vorhandenes Projekt und erben dessen Labels.
    - Aufgaben, deren Name es schon gibt, werden übersprungen: erneut ausführen ist gefahrlos.

.EXAMPLE
    .\create_tasks.ps1 -Collection Sammlung-Rechts-01 -WhatIf     # nur anzeigen
    .\create_tasks.ps1 -Collection Sammlung-Rechts-01
    .\create_tasks.ps1 -Collection Sammlung-Rechts-02 -Part training
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)][string]$Collection,
    [ValidateSet('training', 'test', 'both')][string]$Part = 'both',
    [string]$Url = 'http://localhost:8090',
    [int]$ProjectId,
    [string]$ShareDir = (Join-Path $PSScriptRoot '..\..\sources\dartvision\DartVision'),
    [string]$SessionsCsv = (Join-Path $PSScriptRoot '..\..\sources\dartvision\tools\groundtruth\sessions.csv'),
    [PSCredential]$Credential
)

$ErrorActionPreference = 'Stop'
$folder = Join-Path $ShareDir $Collection
if (-not (Test-Path -LiteralPath $folder)) { throw "Sammlung nicht gefunden: $folder" }

# ------------------------------------------------------------------ Aufteilung aus sessions.csv

$split = @{}
foreach ($line in Get-Content -LiteralPath $SessionsCsv -Encoding UTF8) {
    if ($line.StartsWith('#') -or -not $line.Trim()) { continue }
    $cols = $line.Split(';')
    if ($cols.Count -lt 3 -or $cols[0] -notmatch '^\d{8}-\d{6}$') { continue }
    $note = if ($cols.Count -ge 4) { $cols[3] } else { '' }
    $entry = @{ Side = $cols[1]; Purpose = $cols[2]; TrainLast = $null; TestFirst = $null }
    if ($note -match 'Training img_(\d+)-(\d+)') { $entry.TrainLast = [int]$Matches[2] }
    if ($note -match 'Test ab img_(\d+)') { $entry.TestFirst = [int]$Matches[1] }
    $split[$cols[0]] = $entry
}

function Get-PartOf([hashtable]$entry, [int]$index) {
    switch ($entry.Purpose) {
        'training' { return 'training' }
        'test' { return 'test' }
        default {
            if ($null -eq $entry.TrainLast -or $null -eq $entry.TestFirst) { return $null }
            if ($index -le $entry.TrainLast) { return 'training' }
            if ($index -ge $entry.TestFirst) { return 'test' }
            return 'test'   # Fotos zwischen den Grenzen (ohne Wurf) gehören zum Test
        }
    }
}

# ------------------------------------------------------------------ Aufgaben zusammenstellen

$files = Get-ChildItem -LiteralPath $folder -File -Filter '*.jpg'
# Nur Sitzungen mit Wurffotos (reine Kalibrier-Sitzungen haben nichts zu markieren).
$sessions = $files | ForEach-Object { if ($_.Name -match '^(\d{8}-\d{6})_img_') { $Matches[1] } } | Sort-Object -Unique
$parts = if ($Part -eq 'both') { @('training', 'test') } else { @($Part) }

$tasks = @()
foreach ($session in $sessions) {
    if (-not $split.ContainsKey($session)) {
        Write-Warning "$session steht nicht in sessions.csv – übersprungen. Erst Aufteilung festlegen, dann markieren."
        continue
    }
    $entry = $split[$session]
    $calib = @($files | Where-Object { $_.Name -like "${session}_calib_*.jpg" } | Sort-Object Name)
    foreach ($p in $parts) {
        $images = @($files | Where-Object {
            $_.Name -match "^${session}_img_(\d+)\.jpg$" -and (Get-PartOf $entry ([int]$Matches[1])) -eq $p
        } | Sort-Object Name)
        if ($images.Count -eq 0) { continue }
        $label = if ($p -eq 'training') { 'Training' } else { 'Test' }
        $tasks += [pscustomobject]@{
            Name   = "$session $($entry.Side) $label"
            Files  = @($calib + $images | ForEach-Object { "$Collection/$($_.Name)" })
            Images = $images.Count
            Range  = "$($images[0].Name -replace '^.*_(img_\d+)\.jpg$','$1') – $($images[-1].Name -replace '^.*_(img_\d+)\.jpg$','$1')"
        }
    }
}

if ($tasks.Count -eq 0) { Write-Host 'Keine Aufgaben anzulegen.'; return }
$tasks | ForEach-Object { Write-Host ("{0}: {1} Fotos ({2}) + Kalibrierfotos" -f $_.Name, $_.Images, $_.Range) }
if ($WhatIfPreference) { return }

# ------------------------------------------------------------------ CVAT

if (-not $Credential) { $Credential = Get-Credential -Message "CVAT-Anmeldung ($Url)" }
$pair = '{0}:{1}' -f $Credential.UserName, $Credential.GetNetworkCredential().Password
$headers = @{ Authorization = 'Basic ' + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($pair)) }

function Invoke-Cvat([string]$Method, [string]$Path, $Body) {
    $request = @{ Method = $Method; Uri = "$Url$Path"; Headers = $headers; ContentType = 'application/json; charset=utf-8' }
    if ($null -ne $Body) { $request.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 10 -Compress)) }
    return Invoke-RestMethod @request
}

$labels = @(
    @{
        name = 'tip'; type = 'points'
        attributes = @(
            @{ name = 'visibility'; mutable = $true; input_type = 'select'; default_value = 'sichtbar'; values = @('sichtbar', 'teilweise', 'verdeckt') },
            @{ name = 'dart_set'; mutable = $false; input_type = 'select'; default_value = 'rot'; values = @('rot', 'blau-gelb', 'silber-rot', 'unbekannt') }
        )
    },
    @{ name = 'axis'; type = 'polyline'; attributes = @() }
)

foreach ($task in $tasks) {
    $existing = Invoke-Cvat GET ("/api/tasks?name=" + [Uri]::EscapeDataString($task.Name)) $null
    if (@($existing.results | Where-Object { $_.name -eq $task.Name }).Count -gt 0) {
        Write-Host "$($task.Name): gibt es schon – übersprungen."
        continue
    }
    if (-not $PSCmdlet.ShouldProcess($task.Name, 'CVAT-Aufgabe anlegen')) { continue }

    $spec = @{ name = $task.Name }
    if ($ProjectId) { $spec.project_id = $ProjectId } else { $spec.labels = $labels }
    $created = Invoke-Cvat POST '/api/tasks' $spec

    Invoke-Cvat POST "/api/tasks/$($created.id)/data" @{
        image_quality  = 95
        server_files   = $task.Files
        sorting_method = 'lexicographical'
        use_cache      = $true
    } | Out-Null
    Write-Host "$($task.Name): angelegt (Aufgabe $($created.id)), Bilder werden eingelesen."
}

Write-Host ''
Write-Host "Fertig. In CVAT unter $Url/tasks erscheinen die Aufgaben, sobald das Einlesen durch ist."
