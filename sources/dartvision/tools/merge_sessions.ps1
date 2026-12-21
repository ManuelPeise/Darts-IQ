<#
.SYNOPSIS
    Holt die DartVision-Sitzungen vom Handy, führt sie in einem Ordner zusammen und löscht sie danach auf dem Handy.

.DESCRIPTION
    Ablauf:
      1. Pull:          Alle Sitzungen (Documents/DartVision/yyyyMMdd-HHmmss) per adb nach <Source>\<Sitzung>.
      2. Zusammenführen: Kopie nach <Target> mit Sitzungsnamen als Präfix, weil jede Sitzung mit img_0001 beginnt.
                         Was schon in irgendeinem Ordner "Sammlung*" liegt (auch umbenannt, z. B. Sammlung-Rechts-01),
                         wird nicht noch einmal kopiert:
                         20261221-093012\img_0001.jpg  ->  Sammlung\20261221-093012_img_0001.jpg
                         Bildverweise in CSV/JSON (throws.csv: image/reference/empty) werden mit umbenannt.
                         Vorhandenes wird übersprungen, das Skript kann also nach jedem Pull erneut laufen.
      3. Prüfen:        Je Sitzung: Liegt jede Datei vom Handy lokal mit gleicher Größe vor?
      4. Löschen:       Nur geprüfte Sitzungen, nach einer Rückfrage (ohne Rückfrage: -Force).
    Läuft die App noch, wird die neueste Sitzung weder geholt noch zusammengeführt noch gelöscht: Sie wird evtl. noch
    geschrieben, und eine halbe Kopie (throws.csv ohne die letzten Würfe) würde später nicht mehr ergänzt.

    Der Ordner "Archiv" und der Zielordner werden nie gelesen oder verändert.

.PARAMETER Source      Ordner für die gepullten Sitzungen. Standard: sources\dartvision\DartVision
.PARAMETER Target      Zielordner der Sammlung. Standard: <Source>\Sammlung
.PARAMETER NoPull      Nichts vom Handy holen, nur zusammenführen.
.PARAMETER NoDelete    Nichts auf dem Handy löschen.
.PARAMETER Force       Ohne Rückfrage löschen (nur geprüfte Sitzungen).
.PARAMETER Adb         Pfad zu adb.exe, falls adb nicht im PATH liegt.

.EXAMPLE
    .\merge_sessions.ps1 -WhatIf      # nur anzeigen, was passieren würde (holt und löscht nichts)
    .\merge_sessions.ps1              # holen, zusammenführen, prüfen, nach Rückfrage löschen
    .\merge_sessions.ps1 -NoDelete    # holen und zusammenführen, Handy unverändert lassen
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$Source = (Join-Path $PSScriptRoot '..\DartVision'),
    [string]$Target,
    [switch]$NoPull,
    [switch]$NoDelete,
    [switch]$Force,
    [string]$Adb
)

$ErrorActionPreference = 'Stop'
$PhoneRoot = '/sdcard/Documents/DartVision'
# Release und Build "internal" (applicationIdSuffix .internal) schreiben in denselben Ordner
$AppPackages = @('de.dartsiq.dartvision', 'de.dartsiq.dartvision.internal')
$SessionPattern = '^\d{8}-\d{6}$'

$Source = (Resolve-Path $Source).Path
if (-not $Target) { $Target = Join-Path $Source 'Sammlung' }
$targetFull = [IO.Path]::GetFullPath($Target)

# ------------------------------------------------------------------ adb

function Find-Adb {
    if ($Adb) { return $Adb }
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $sdk = Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'
    if (Test-Path $sdk) { return $sdk }
    throw 'adb nicht gefunden. Android SDK Platform-Tools installieren oder -Adb <Pfad zu adb.exe> angeben.'
}

# adb schreibt Fortschritt nach stderr; mit 'Stop' würde PowerShell 5.1 das als Fehler werten.
function Invoke-AdbRaw {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    $out = & $script:AdbExe @Arguments 2>&1
    return @($out | ForEach-Object { "$_".TrimEnd("`r") })
}

function Invoke-Adb {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments)
    $out = Invoke-AdbRaw @Arguments
    if ($LASTEXITCODE -ne 0) { throw "adb $($Arguments -join ' ') fehlgeschlagen:`n$($out -join "`n")" }
    return $out
}

# Dateien einer Sitzung auf dem Handy: Name -> Größe in Bytes
function Get-PhoneFiles([string]$session) {
    $files = @{}
    $lines = Invoke-Adb shell "find '$PhoneRoot/$session' -type f -exec stat -c '%s|%n' {} +"
    foreach ($line in $lines) {
        if ($line -match '^(\d+)\|(.+)$') { $files[[IO.Path]::GetFileName($Matches[2])] = [long]$Matches[1] }
    }
    return $files
}

$phoneSessions = @()
$appRunning = $false
$runningSession = $null
if (-not $NoPull -or -not $NoDelete) {
    $script:AdbExe = Find-Adb
    $state = (Invoke-AdbRaw get-state | Out-String).Trim()
    if ($state -ne 'device') {
        throw "Kein Handy verbunden (adb get-state: $state). USB-Debugging an und Verbindung am Handy erlauben."
    }
    $phoneSessions = @(Invoke-Adb shell "ls -1 '$PhoneRoot'" | Where-Object { $_ -match $SessionPattern } | Sort-Object)
    Write-Host ("Handy: {0} Sitzungen in {1}" -f $phoneSessions.Count, $PhoneRoot)

    $appRunning = [bool](($AppPackages | ForEach-Object { Invoke-AdbRaw shell pidof $_ } | Out-String).Trim())
    if ($appRunning -and $phoneSessions.Count -gt 0) {
        $script:runningSession = $phoneSessions[-1]
        Write-Warning "Die App läuft noch: Sitzung $runningSession bleibt unberührt. Für sie die App schließen und das Skript erneut starten."
        $phoneSessions = @($phoneSessions | Where-Object { $_ -ne $runningSession })
    }
}

# ------------------------------------------------------------------ 1. Pull

if (-not $NoPull) {
    foreach ($session in $phoneSessions) {
        if ($PSCmdlet.ShouldProcess("$PhoneRoot/$session", "Vom Handy holen nach $Source")) {
            Write-Host "Hole $session ..."
            Invoke-Adb pull "$PhoneRoot/$session" $Source | Select-Object -Last 1 | Write-Host
        }
    }
}

# ------------------------------------------------------------------ 2. Zusammenführen

# Verweise auf Bilder; (?<![\w-]) verhindert doppelte Präfixe bei erneutem Lauf.
$imageRef = '(?<![\w-])((?:img|calib)_\d+\.(?:jpg|jpeg|png|json))'
$utf8 = New-Object System.Text.UTF8Encoding($false)

$sessions = @(Get-ChildItem -LiteralPath $Source -Directory |
    Where-Object { $_.Name -match $SessionPattern -and $_.FullName -ne $targetFull -and $_.Name -ne $runningSession } |
    Sort-Object Name)

# Dateinamen aller bisherigen Sammlungen (Sammlung, Sammlung-Rechts-01, ...), auch in Unterordnern (z. B. aufgeteilt
# in <Sitzung>-training/-test für CVAT): schon Zusammengeführtes nicht doppelt kopieren.
$merged = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
Get-ChildItem -LiteralPath $Source -Directory -Filter 'Sammlung*' | ForEach-Object {
    Get-ChildItem -LiteralPath $_.FullName -File -Recurse | ForEach-Object { [void]$merged.Add($_.Name) }
}

if ($sessions.Count -gt 0 -and -not (Test-Path -LiteralPath $Target)) {
    if ($PSCmdlet.ShouldProcess($Target, 'Zielordner anlegen')) {
        New-Item -ItemType Directory -Path $Target | Out-Null
    }
}

$copied = 0; $skipped = 0; $images = 0
foreach ($session in $sessions) {
    $prefix = $session.Name
    $files = Get-ChildItem -LiteralPath $session.FullName -File
    $new = 0
    foreach ($file in $files) {
        $dest = Join-Path $Target ($prefix + '_' + $file.Name)
        if ($merged.Contains($prefix + '_' + $file.Name)) { $skipped++; continue }
        if (-not $PSCmdlet.ShouldProcess($dest, "Kopieren aus $prefix")) { continue }

        if ($file.Extension -in '.csv', '.json', '.txt') {
            $text = [IO.File]::ReadAllText($file.FullName, $utf8)
            $text = [regex]::Replace($text, $imageRef, $prefix + '_$1')
            [IO.File]::WriteAllText($dest, $text, $utf8)
        }
        else {
            Copy-Item -LiteralPath $file.FullName -Destination $dest
        }
        [void]$merged.Add($prefix + '_' + $file.Name)
        $copied++; $new++
        if ($file.Name -like 'img_*.jpg') { $images++ }
    }
    if ($new -gt 0) { Write-Host ("{0}: {1} von {2} Dateien neu in der Sammlung" -f $prefix, $new, $files.Count) }
}

$total = @($merged | Where-Object { $_ -like '*_img_*.jpg' }).Count
Write-Host ''
Write-Host ("Sammlung: {0} Dateien kopiert ({1} Wurfbilder), {2} schon vorhanden. Wurfbilder in allen Sammlungen: {3}" -f $copied, $images, $skipped, $total)

# ------------------------------------------------------------------ 3. Prüfen und 4. Löschen

if ($NoDelete -or $phoneSessions.Count -eq 0) { return }

$deletable = @()
foreach ($session in $phoneSessions) {
    $local = Join-Path $Source $session
    $phone = Get-PhoneFiles $session
    $missing = @($phone.Keys | Where-Object {
        $f = Join-Path $local $_
        -not (Test-Path -LiteralPath $f) -or (Get-Item -LiteralPath $f).Length -ne $phone[$_]
    })
    # Auch in der Sammlung muss jedes Wurfbild liegen.
    $notMerged = @($phone.Keys | Where-Object { $_ -like 'img_*.jpg' -and -not $merged.Contains("${session}_$_") })

    if ($phone.Count -eq 0) {
        Write-Warning "$session ist auf dem Handy leer – wird gelöscht, falls gewünscht."
        $deletable += $session
    }
    elseif ($missing.Count -gt 0 -or $notMerged.Count -gt 0) {
        Write-Warning ("{0}: {1} Dateien fehlen lokal oder weichen ab, {2} Wurfbilder fehlen in der Sammlung – bleibt auf dem Handy." -f $session, $missing.Count, $notMerged.Count)
    }
    else {
        $deletable += $session
    }
}

if ($deletable.Count -eq 0) {
    Write-Host 'Nichts zu löschen.'
    return
}

Write-Host ''
Write-Host ("Vollständig gesichert und löschbar ({0}): {1}" -f $deletable.Count, ($deletable -join ', '))
if (-not $Force -and -not $WhatIfPreference) {
    $answer = Read-Host 'Diese Sitzungen jetzt auf dem Handy löschen? (j/n)'
    if ($answer -notmatch '^(j|ja|y|yes)$') {
        Write-Host 'Nichts gelöscht.'
        return
    }
}

foreach ($session in $deletable) {
    if (-not $PSCmdlet.ShouldProcess("$PhoneRoot/$session", 'Auf dem Handy löschen')) { continue }
    Invoke-Adb shell "rm -rf '$PhoneRoot/$session'" | Out-Null
    # Einträge der Medienbibliothek entfernen, sonst zählt die App die gelöschten Fotos noch mit.
    Invoke-AdbRaw shell "content delete --uri content://media/external/file --where `"relative_path='Documents/DartVision/$session/'`"" | Out-Null
    Write-Host "Gelöscht: $session"
}
