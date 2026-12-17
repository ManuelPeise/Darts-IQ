<#
.SYNOPSIS
  Wertet ein Spitzen-Modell auf den markierten Sitzungen aus (ganze Kette: Erkennung + Modell + Drähte + Feld),
  gemessen in mm gegen die CVAT-Markierungen.
.EXAMPLE
  .\evaluate.ps1                          # neuestes Modell aus tools\ml\models, beide Sitzungen
  .\evaluate.ps1 -Model .\models\tip_net_20261215-1331.onnx
  .\evaluate.ps1 -Classic                 # zum Vergleich ohne Modell (klassische Spitzenverfolgung)
.NOTES
  Aussagekräftig sind nur Würfe, die NICHT im Training waren: 20261214-140322 (rechts) und 20261215-161338 ab img_0096 (links).
#>
param(
    [string]$Model,
    # Prüfsatz 1 (17.12., nie im Training) zuerst; dann die älteren Testsätze; 172133 ist Training (nur zur Kontrolle)
    [string[]]$Sessions = @("20261217-101434", "20261217-095235", "20261214-140322", "20261215-161338", "20261214-172133"),
    [switch]$Classic
)

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$env:PYTHONIOENCODING = "utf-8"
$env:PYTHONUTF8 = "1"
$ml = $PSScriptRoot
$tools = Split-Path $ml -Parent
$root = Split-Path $tools -Parent
$py = Join-Path $ml ".venv\Scripts\python.exe"
if (-not (Test-Path $py)) { throw "Python-Umgebung fehlt. Zuerst .\train.ps1 ausführen." }

# onnxruntime nachinstallieren, falls die Umgebung älter ist
$ErrorActionPreference = "Continue"
& $py -c "import onnxruntime" *> $null
$hasOrt = ($LASTEXITCODE -eq 0)
$ErrorActionPreference = "Stop"
if (-not $hasOrt) {
    Write-Host "Installiere onnxruntime (einmalig) ..."
    & $py -m pip install onnxruntime
    if ($LASTEXITCODE -ne 0) { throw "onnxruntime konnte nicht installiert werden." }
}

if (-not $Classic -and -not $Model) {
    $latest = Get-ChildItem (Join-Path $ml "models") -Filter "*.onnx" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latest) { throw "Kein Modell in tools\ml\models gefunden." }
    $Model = $latest.FullName
}
# Bilder vor img_0010 der großen Serie: dort wurde zwischendurch neu kalibriert
# 20261215-161338: nur der Testteil (linke Position, nicht im Training, Kalibrierung calib_0060)
$first = @{ "20261214-172133" = "img_0010.jpg"; "20261215-161338" = "img_0096.jpg" }

$name = if ($Classic) { "klassisch" } else { [System.IO.Path]::GetFileNameWithoutExtension($Model) }
foreach ($s in $Sessions) {
    $gt = Join-Path $tools "groundtruth\${s}_tips.csv"
    if (-not (Test-Path $gt)) { $gt = Join-Path $tools "groundtruth\$s.csv" }
    $out = Join-Path $root "prev\eval\$name\$s"
    New-Item -ItemType Directory -Force -Path $out | Out-Null
    $pyArgs = @((Join-Path $tools "detect_reference.py"), (Join-Path $root "DartVision\$s"), "--gt", $gt, "--out", $out)
    if (-not $Classic) { $pyArgs += @("--model", $Model) }
    if ($first.ContainsKey($s)) { $pyArgs += @("--first", $first[$s]) }
    Write-Host ""
    Write-Host "=== $s ($name) ==="
    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & $py @pyArgs 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath "$out.log" |
        Where-Object { $_ -match "FALSCH|Richtig|Fehler der|nach dart|nur BEST|kein Dart" }
    $ErrorActionPreference = $previous
}
Write-Host ""
Write-Host "Vollständige Protokolle: $(Join-Path $root "prev\eval\$name")"
