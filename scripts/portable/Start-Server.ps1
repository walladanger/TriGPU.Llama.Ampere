# llamAmpere portable launcher.
# Finds a GGUF model in the models\ folder next to this script, starts llama-server
# with --preset auto, and opens the built-in web chat UI when the server is healthy.
# Extra arguments are passed through to llama-server.

$ErrorActionPreference = "Stop"
$Root      = $PSScriptRoot
$ServerExe = Join-Path $Root "bin\llama-server.exe"
$ModelsDir = Join-Path $Root "models"
$Url       = "http://127.0.0.1:8080"

function Show-ModelHelp {
    Write-Host ""
    Write-Host "No .gguf model found in:"
    Write-Host "  $ModelsDir"
    Write-Host ""
    Write-Host "Download a model for your GPU (8-24 GB RTX 30-series) and place the .gguf"
    Write-Host "file in the models folder, then run this launcher again:"
    Write-Host ""
    Write-Host "  Qwen4-35B-A3B  24GB: https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-24GB-4.6bpw-GGUF"
    Write-Host "  Qwen4-35B-A3B  12GB: https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-12GB-3.5bpw-GGUF"
    Write-Host "  Qwen4-35B-A3B  10GB: https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-10GB-3.1bpw-GGUF"
    Write-Host "  Qwen4-35B-A3B   8GB: https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-8GB-2.9bpw-GGUF"
    Write-Host "  Inkling 2 Mini 24GB: https://huggingface.co/jakeatx/Inkling-2-Mini-ATX-GGUF"
    Write-Host "  Qwen3.8 27B    24GB: https://huggingface.co/jakeatx/qwen3.8-27b-Swift1.5-Uncensored-ATX-AI4"
    Write-Host "  Full lineup: see README.txt in this folder"
    Write-Host ""
}

if (-not (Test-Path $ServerExe)) {
    Write-Host "llama-server.exe not found next to this launcher." -ForegroundColor Red
    Read-Host "Press Enter to exit"
    exit 1
}

New-Item -ItemType Directory -Force -Path $ModelsDir | Out-Null

$model = Get-ChildItem -Path $ModelsDir -Filter *.gguf -File |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $model) {
    Show-ModelHelp
    Read-Host "Press Enter to exit"
    exit 1
}

Write-Host "Starting llama-server with model:"
Write-Host "  $($model.Name)  ($([math]::Round($model.Length / 1GB, 2)) GB)"
Write-Host "Web UI will open at $Url once the server is ready."
Write-Host "Leave this window open; close it (or press Ctrl+C) to stop the server."
Write-Host ""

$serverArgs = @("-m", $model.FullName, "--preset", "auto") + $args

$server = Start-Process -FilePath $ServerExe -ArgumentList $serverArgs -WorkingDirectory $Root -PassThru -NoNewWindow

# Poll /health until the server responds, then open the browser.
$deadline = (Get-Date).AddMinutes(15)
$opened = $false
while (-not $server.HasExited) {
    Start-Sleep -Seconds 2
    if ($opened) { break }
    if ((Get-Date) -gt $deadline) { break }
    try {
        $r = Invoke-WebRequest -Uri "$Url/health" -UseBasicParsing -TimeoutSec 2
        if ($r.StatusCode -eq 200) {
            Start-Process $Url
            $opened = $true
        }
    } catch { }
}

Wait-Process -Id $server.Id

if ($server.ExitCode -ne 0) {
    Write-Host ""
    Write-Host "llama-server exited with code $($server.ExitCode) - see the messages above." -ForegroundColor Red
    Read-Host "Press Enter to exit"
}