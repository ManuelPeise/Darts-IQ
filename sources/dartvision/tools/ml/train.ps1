<#
.SYNOPSIS
  Trainiert das Spitzen-Modell lokal (Windows/PowerShell): Python-Umgebung anlegen, Datensätze aus den
  CVAT-Markierungen bauen, trainieren, auf einer zurückgehaltenen Sitzung testen, als ONNX exportieren.
.EXAMPLE
  .\train.ps1                                   # Standard: Training auf 20261214-172133, Test auf 20261214-140322
  .\train.ps1 -Steps 1000                       # kurzer Probelauf
  .\train.ps1 -Final                            # Endmodell auf ALLEN Sitzungen (ohne Test)
  .\train.ps1 -Sessions a,b,c -TestSession b    # eigene Auswahl
  .\train.ps1 -Rebuild                          # Datensätze neu bauen (z. B. nach neuer Markierung)
  .\train.ps1 -TorchIndex https://download.pytorch.org/whl/cu128   # mit NVIDIA-Grafikkarte (passende CUDA-Version)
#>
param(
    # Sitzungen mit CVAT-Export unter tools\groundtruth\cvat\<sitzung>.zip
    [string[]]$Sessions = @("20261214-140322", "20261214-172133"),
    # Diese Sitzung wird nur zum Testen verwendet (nie im Training)
    [string]$TestSession = "20261214-140322",
    # Endmodell auf allen Sitzungen trainieren (kein Test)
    [switch]$Final,
    [int]$Steps = 3000,
    [int]$Batch = 16,
    # Datensätze neu bauen
    [switch]$Rebuild,
    # Paketquelle für PyTorch: CPU (Standard) oder CUDA-Variante, siehe https://pytorch.org/get-started/locally/
    [string]$TorchIndex = "https://download.pytorch.org/whl/cpu"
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
    $zip = Join-Path $tools "groundtruth\cvat\$s.zip"
    $dir = Join-Path $root "DartVision\$s"
    $npz = Join-Path $data "$s.npz"
    if (-not (Test-Path $zip)) { throw "CVAT-Export fehlt: $zip" }
    if (-not (Test-Path $dir)) { throw "Bilder fehlen: $dir" }
    if ($Rebuild -or -not (Test-Path $npz)) {
        Write-Host "Baue Datensatz $s ..."
        Invoke-Py @((Join-Path $ml "build_dataset.py"), $zip, $dir, "--out", $npz)
    }
    $sets[$s] = $npz
}

# 3. Training (+ Test auf zurückgehaltener Sitzung)
$stamp = Get-Date -Format "yyyyMMdd-HHmm"
if ($Final) {
    $train = $Sessions | ForEach-Object { $sets[$_] }
    $test = @()
    $name = "tip_net_final_$stamp"
} else {
    if (-not $sets.ContainsKey($TestSession)) { throw "Testsitzung $TestSession ist nicht in -Sessions enthalten." }
    $train = $Sessions | Where-Object { $_ -ne $TestSession } | ForEach-Object { $sets[$_] }
    $test = @($sets[$TestSession])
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
