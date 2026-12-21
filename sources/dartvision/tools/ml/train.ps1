<#
.SYNOPSIS
  Trainiert das Spitzen-Modell lokal (Windows/PowerShell): Python-Umgebung anlegen, Datensätze aus den
  CVAT-Markierungen bauen, trainieren, auf einer zurückgehaltenen Sitzung testen, als ONNX exportieren.
.EXAMPLE
  .\train.ps1                                   # Standard: Training auf 20261214-172133, Test auf 20261214-140322
  .\train.ps1 -Steps 1000                       # kurzer Probelauf
  .\train.ps1 -Final                            # Endmodell auf ALLEN Sitzungen (ohne Test)
  .\train.ps1 -Sessions a,b,c -TestSessions b  # eigene Auswahl
  .\train.ps1 -Rebuild                          # Datensätze neu bauen (z. B. nach neuer Markierung)
  .\train.ps1 -TorchIndex https://download.pytorch.org/whl/cu130   # mit NVIDIA-Grafikkarte (passende CUDA-Version)
.NOTES
  Teil einer Sitzung: "<sitzung>:<erstes Bild>-<letztes Bild>", z. B. "20261215-161338:img_0096-img_0124"
  (Grenze an einen Rundenbeginn legen, sonst steckt derselbe Dart in Training und Test).
  Sitzung aus einer Sammlung (merge_sessions.ps1, Dateien mit Präfix, ein CVAT-Export für mehrere Sitzungen):
  "<sitzung>[:<erstes>-<letztes>]@<export>", z. B. "20261220-203432:img_0001-img_0237@rechts-20261221_part_01"
  (Export unter tools\groundtruth\cvat\<export>.zip, Bilder werden in DartVision\Sammlung* gesucht).
  Ältere Sitzungen ohne @ werden in DartVision\<sitzung> oder DartVision\Archiv\<sitzung> gesucht.
  Nur auswerten, nicht trainieren: -EvalModel .\models\tip_net_20261218-2132.pt (Vergleich alt/neu auf -TestSessions).
#>
param(
    # Sitzungen mit CVAT-Export unter tools\groundtruth\cvat\<sitzung>.zip
    [string[]]$Sessions = @(
        "20261214-140322", "20261214-172133",
        "20261215-161338:img_0001-img_0095",   # rechts (bis 0057) und links (0061-0095)
        "20261215-161338:img_0096-img_0124",   # links, nur Test
        "20261216-163908",                     # rechts
        "20261217-081117"                      # links, 3 Dart-Sets
    ),
    # Diese Sitzungen bzw. Teile werden nur zum Testen verwendet (nie im Training)
    [string[]]$TestSessions = @("20261214-140322", "20261215-161338:img_0096-img_0124"),
    # Endmodell auf allen Sitzungen trainieren (kein Test)
    [switch]$Final,
    [int]$Steps = 3000,
    [int]$Batch = 16,
    # Datensätze neu bauen
    [switch]$Rebuild,
    # Paketquelle für PyTorch: CPU (Standard) oder CUDA-Variante, siehe https://pytorch.org/get-started/locally/
    [string]$TorchIndex = "https://download.pytorch.org/whl/cpu",
    # Vorhandenes Modell (.pt) nur auf den Testsitzungen auswerten, ohne Training
    [string]$EvalModel
)

$ErrorActionPreference = "Stop"
# Umlaute aus Python korrekt anzeigen
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$env:PYTHONIOENCODING = "utf-8"
$env:PYTHONUTF8 = "1"
$ml = $PSScriptRoot
$tools = Split-Path $ml -Parent
$root = Split-Path $tools -Parent
$venv = Join-Path $ml ".venv"
$py = Join-Path $venv "Scripts\python.exe"
$data = Join-Path $ml "data"
$models = Join-Path $ml "models"
New-Item -ItemType Directory -Force -Path $data, $models | Out-Null

function Invoke-Py([string[]]$PyArgs) {
    & $py @PyArgs
    if ($LASTEXITCODE -ne 0) { throw "Python-Aufruf fehlgeschlagen: $($PyArgs -join ' ')" }
}

# 1. Python-Umgebung (einmalig)
if (-not (Test-Path $py)) {
    Write-Host "Lege Python-Umgebung an: $venv"
    py -3 -m venv $venv
    if ($LASTEXITCODE -ne 0) { throw "Python 3 (py-Launcher) nicht gefunden. Python 3.10-3.12 installieren." }
}
$marker = Join-Path $venv ".installed-$(($TorchIndex -split '/')[-1])"
if (-not (Test-Path $marker)) {
    Write-Host "Installiere Pakete (einmalig, PyTorch aus $TorchIndex) ..."
    Invoke-Py @("-m", "pip", "install", "--upgrade", "pip")
    Invoke-Py @("-m", "pip", "install", "-r", (Join-Path $ml "requirements.txt"))
    # PyTorch aus der gewählten Quelle (CPU oder CUDA); eine andere bereits installierte Variante wird ersetzt
    try { & $py -m pip uninstall -y torch *> $null } catch { }
    Invoke-Py @("-m", "pip", "install", "torch", "--index-url", $TorchIndex)
    Get-ChildItem $venv -Filter ".installed-*" | Remove-Item -Force
    New-Item -ItemType File -Path $marker -Force | Out-Null
}
Invoke-Py @("-c", "import torch; print('PyTorch', torch.__version__, '| Grafikkarte:', torch.cuda.is_available())")

# 2. Datensätze aus den CVAT-Markierungen
$sets = @{}
foreach ($s in $Sessions) {
    $spec, $export = $s -split "@", 2
    $folder, $range = $spec -split ":", 2
    $npz = Join-Path $data "$($s -replace '[:@]', '_').npz"
    $prefix = $null
    if ($export) {
        # Sammlung: ein Export für mehrere Sitzungen, Bilder mit Präfix "<sitzung>_"
        $zip = Join-Path $tools "groundtruth\cvat\$export.zip"
        $prefix = $folder
        $dir = Get-ChildItem (Join-Path $root "DartVision") -Directory -Filter "Sammlung*" |
            ForEach-Object { $_; Get-ChildItem $_.FullName -Directory } |
            Where-Object { Get-ChildItem $_.FullName -Filter "${folder}_img_*.jpg" -File | Select-Object -First 1 } |
            Select-Object -First 1 -ExpandProperty FullName
        if (-not $dir) { throw "Bilder von $folder in keinem Ordner DartVision\Sammlung* gefunden." }
    } else {
        $zip = Join-Path $tools "groundtruth\cvat\$folder.zip"
        $dir = Join-Path $root "DartVision\$folder"
        if (-not (Test-Path $dir)) { $dir = Join-Path $root "DartVision\Archiv\$folder" }
    }
    if (-not (Test-Path $zip)) { throw "CVAT-Export fehlt: $zip" }
    if (-not (Test-Path $dir)) { throw "Bilder fehlen: $dir" }
    if ($Rebuild -or -not (Test-Path $npz)) {
        Write-Host "Baue Datensatz $s ..."
        $buildArgs = @((Join-Path $ml "build_dataset.py"), $zip, $dir, "--out", $npz)
        if ($prefix) { $buildArgs += @("--prefix", $prefix) }
        if ($range) {
            $first, $last = $range -split "-", 2
            $buildArgs += @("--first", "$first.jpg", "--last", "$last.jpg")
        }
        Invoke-Py $buildArgs
    }
    $sets[$s] = $npz
}

# 3. Training (+ Test auf zurückgehaltener Sitzung)
if ($EvalModel) {
    $test = @($TestSessions | ForEach-Object { if (-not $sets.ContainsKey($_)) { throw "Testsitzung $_ ist nicht in -Sessions enthalten." }; $sets[$_] })
    if (-not $test) { throw "-EvalModel braucht -TestSessions." }
    & $py (Join-Path $ml "train_tip.py") --eval-model $EvalModel --test @test
    if ($LASTEXITCODE -ne 0) { throw "Auswertung fehlgeschlagen." }
    return
}
$stamp = Get-Date -Format "yyyyMMdd-HHmm"
if ($Final) {
    $train = $Sessions | ForEach-Object { $sets[$_] }
    $test = @()
    $name = "tip_net_final_$stamp"
} else {
    foreach ($t in $TestSessions) {
        if (-not $sets.ContainsKey($t)) { throw "Testsitzung $t ist nicht in -Sessions enthalten." }
    }
    $train = $Sessions | Where-Object { $TestSessions -notcontains $_ } | ForEach-Object { $sets[$_] }
    $test = @($TestSessions | ForEach-Object { $sets[$_] })
    if (-not $train) { throw "Keine Sitzung zum Trainieren übrig." }
    $name = "tip_net_$stamp"
}
$pt = Join-Path $models "$name.pt"
$onnx = Join-Path $models "$name.onnx"
$log = Join-Path $models "$name.log"
$trainArgs = @((Join-Path $ml "train_tip.py"), "--train") + $train + @("--steps", $Steps, "--batch", $Batch, "--out", $pt, "--onnx", $onnx)
if ($test) { $trainArgs += @("--test") + $test }
Write-Host "Training: $Steps Schritte (Protokoll: $log)"
# Warnungen von Python (Fehlerkanal) nicht als Abbruch werten - entscheidend ist der Rückgabewert
$previous = $ErrorActionPreference
$ErrorActionPreference = "Continue"
& $py @trainArgs 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $log
$exit = $LASTEXITCODE
$ErrorActionPreference = $previous
if ($exit -ne 0) { throw "Training fehlgeschlagen (Rückgabewert $exit), siehe $log" }
Write-Host ""
Write-Host "Fertig: $pt"
Write-Host "        $onnx"
