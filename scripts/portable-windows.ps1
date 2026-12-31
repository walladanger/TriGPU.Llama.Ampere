# Builds llama-server (CUDA + embedded web UI) and packages a Windows portable ZIP:
#   llamAmpere-portable-win-x64\
#     bin\               llama-server.exe + the CUDA runtime DLLs it imports
#     models\            drop .gguf files here (launcher picks the newest one)
#     start-server.bat   double-click to start the server and open the web UI
#     Start-Server.ps1   launcher logic
#     README.txt
#
# Usage:
#   .\scripts\portable-windows.ps1                     # build + stage + zip
#   .\scripts\portable-windows.ps1 -SkipBuild          # reuse an existing build dir
#   .\scripts\portable-windows.ps1 -BuildDirectory build-portable -OutputDirectory dist

[CmdletBinding()]
param(
    [string]$BuildDirectory = "build-portable",
    [string]$OutputDirectory = "dist",
    [switch]$SkipBuild,
    [switch]$Clean
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$PackageName = "llamAmpere-portable-win-x64"

function Find-Tool($names, $rootFolders) {
    foreach ($n in $names) {
        $c = Get-Command $n -ErrorAction SilentlyContinue
        if ($c) { return $c.Source }
    }
    foreach ($root in $rootFolders) {
        if (-not (Test-Path $root)) { continue }
        foreach ($n in $names) {
            $hit = Get-ChildItem -Path $root -Filter $n -Recurse -ErrorAction SilentlyContinue |
                Select-Object -First 1
            if ($hit) { return $hit.FullName }
        }
    }
    return $null
}

function Find-DumpBin {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $vsPath = & $vswhere -latest -products * -property installationPath 2>$null
        if ($vsPath) {
            $hit = Get-ChildItem -Path (Join-Path $vsPath "VC\Tools\MSVC") -Filter dumpbin.exe -Recurse -ErrorAction SilentlyContinue |
                Where-Object { $_.FullName -match "Hostx64\\x64" } |
                Select-Object -First 1
            if ($hit) { return $hit.FullName }
        }
    }
    return $null
}

function Get-CudaBinDirectory {
    # CUDA 13+ keeps the x64 DLLs under bin\x64; older toolkits put them directly in bin
    $candidates = @()
    if ($env:CUDA_PATH) { $candidates += $env:CUDA_PATH }
    $root = "C:\Program Files\NVIDIA GPU Computing Toolkit\CUDA"
    if (Test-Path $root) {
        $latest = Get-ChildItem $root -Directory | Sort-Object Name -Descending | Select-Object -First 1
        if ($latest) { $candidates += $latest.FullName }
    }
    foreach ($candidate in $candidates) {
        foreach ($sub in @("bin\x64", "bin")) {
            $path = Join-Path $candidate $sub
            if (Test-Path $path) { return $path }
        }
    }
    throw "CUDA toolkit not found (set CUDA_PATH or install under $root)"
}

function Find-VcCrtDirectory {
    # Microsoft.VC142.CRT / .OpenMP ship with Visual Studio / Build Tools; bundling them
    # makes the package runnable on machines without the VC++ 2015-2022 redistributable
    # installed. Layout: <VS root>\VC\Redist\MSVC\<ver>\x64\Microsoft.VC142.CRT
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $searchRoots = @()
    if (Test-Path $vswhere) {
        $vsPath = & $vswhere -latest -products * -property installationPath 2>$null
        if ($vsPath) { $searchRoots += $vsPath }
        foreach ($p in (& $vswhere -products * -property installationPath 2>$null)) { $searchRoots += $p }
    }
    $searchRoots += "${env:ProgramFiles(x86)}\Microsoft Visual Studio"
    $searchRoots += "$env:ProgramFiles\Microsoft Visual Studio"
    $seen = @{}
    foreach ($searchRoot in $searchRoots) {
        if (-not $searchRoot -or -not (Test-Path $searchRoot)) { continue }
        $key = $searchRoot.TrimEnd('\')
        if ($seen.ContainsKey($key)) { continue }
        $seen[$key] = $true
        $hits = Get-ChildItem -Path $searchRoot -Directory -Recurse -Depth 6 -ErrorAction SilentlyContinue |
            Where-Object { ($_.Name -eq "Microsoft.VC142.CRT" -or $_.Name -eq "Microsoft.VC142.OpenMP") -and
                           $_.Parent.FullName -match "\\x64$" -and $_.FullName -notmatch "\\onecore\\" } |
            Sort-Object FullName -Descending
        if ($hits) { return @($hits.FullName) }
    }
    return $null
}

# --- version -------------------------------------------------------------------

$version = "dev"
if (Get-Command git -ErrorAction SilentlyContinue) {
    Push-Location $RepoRoot
    $v = git describe --tags --always --dirty 2>$null
    Pop-Location
    if ($v) { $version = $v -replace "^[vV]", "" }
}

# --- build ---------------------------------------------------------------------

if (-not $SkipBuild) {
    $cmake = Find-Tool @("cmake") @()
    if (-not $cmake) {
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        if (Test-Path $vswhere) {
            $vsPath = & $vswhere -latest -products * -property installationPath 2>$null
            if ($vsPath) {
                $candidate = Join-Path $vsPath "Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe"
                if (Test-Path $candidate) { $cmake = $candidate }
            }
        }
    }
    if (-not $cmake) { throw "cmake not found; install CMake or Visual Studio with CMake support" }

    $buildPath = if ([System.IO.Path]::IsPathRooted($BuildDirectory)) { $BuildDirectory } else { Join-Path $RepoRoot $BuildDirectory }

    if ($Clean -and (Test-Path $buildPath)) { Remove-Item -Recurse -Force $buildPath }

    & $cmake -S $RepoRoot -B $buildPath -G "Visual Studio 17 2022" -A x64 `
        -T host=x64 `
        -DGGML_CUDA=ON `
        -DCMAKE_CUDA_ARCHITECTURES=86 `
        -DLLAMA_BUILD_UI=ON `
        -DLLAMA_BUILD_EXAMPLES=OFF `
        -DLLAMA_BUILD_TESTS=OFF
    if ($LASTEXITCODE -ne 0) {
        # fall back to VS2019 BuildTools if VS2022 is not installed
        if (Test-Path $buildPath) {
            Remove-Item -Force (Join-Path $buildPath "CMakeCache.txt") -ErrorAction SilentlyContinue
            Remove-Item -Recurse -Force (Join-Path $buildPath "CMakeFiles") -ErrorAction SilentlyContinue
        }
        & $cmake -S $RepoRoot -B $buildPath -G "Visual Studio 16 2019" -A x64 -T host=x64 `
            -DGGML_CUDA=ON `
            -DCMAKE_CUDA_ARCHITECTURES=86 `
            -DLLAMA_BUILD_UI=ON `
            -DLLAMA_BUILD_EXAMPLES=OFF `
            -DLLAMA_BUILD_TESTS=OFF
    }
    if ($LASTEXITCODE -ne 0) { throw "cmake configure failed" }

    & $cmake --build $buildPath --config Release --target llama-server -j
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}

# --- locate the built server ---------------------------------------------------

$buildPath = if ([System.IO.Path]::IsPathRooted($BuildDirectory)) { $BuildDirectory } else { Join-Path $RepoRoot $BuildDirectory }
$serverExe = Get-ChildItem -Path $buildPath -Filter llama-server.exe -Recurse |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $serverExe) { throw "llama-server.exe not found under $buildPath (run without -SkipBuild first)" }
Write-Host "Using $($serverExe.FullName)"

# --- stage the portable folder -------------------------------------------------

$stageRoot = Join-Path $OutputDirectory $PackageName
if (Test-Path $stageRoot) { Remove-Item -Recurse -Force $stageRoot }
$binDir = Join-Path $stageRoot "bin"
New-Item -ItemType Directory -Force -Path $binDir, (Join-Path $stageRoot "models") | Out-Null

Copy-Item $serverExe.FullName $binDir

# DLLs next to the exe (curl, etc.)
Get-ChildItem -Path $serverExe.DirectoryName -Filter *.dll -File | ForEach-Object {
    Copy-Item $_.FullName $binDir
}

# CUDA runtime + VC++ CRT DLLs the staged binaries actually import, resolved
# iteratively: newly copied DLLs (cublas, CRT) can import further DLLs
$cudaBin = Get-CudaBinDirectory
$crtBin = Find-VcCrtDirectory
$dumpbin = Find-DumpBin
if (-not $dumpbin) {
    # curated fallback: everything a CUDA-enabled llama-server typically needs
    $needed = @()
    $patterns = @("cudart64*.dll", "cublas64*.dll", "cublasLt64*.dll", "cufft64*.dll", "nvrtc*.dll", "nvrtc-builtins*.dll")
    foreach ($p in $patterns) {
        Get-ChildItem -Path $cudaBin -Filter $p -File -ErrorAction SilentlyContinue | ForEach-Object { $needed += $_.FullName }
    }
    if ($crtBin) {
        foreach ($dir in $crtBin) {
            Get-ChildItem -Path $dir -Filter *.dll -File -ErrorAction SilentlyContinue | ForEach-Object { $needed += $_.FullName }
        }
    }
    foreach ($dll in ($needed | Select-Object -Unique)) {
        Copy-Item $dll $binDir -Force
        Write-Host "Bundled $(Split-Path -Leaf $dll)"
    }
} else {
    $sources = @($cudaBin) + @($crtBin)
    $staged = @{}
    $scanned = @{}
    $unresolved = @()
    Get-ChildItem -Path $binDir -File | ForEach-Object { $staged[$_.Name.ToLowerInvariant()] = $true }
    # worklist of staged files whose imports still need resolving; copied
    # runtime DLLs are appended as they arrive (cublas imports the CRT, etc.)
    $worklist = @(Get-ChildItem -Path $binDir -File)
    while ($worklist.Count -gt 0) {
        $target = $worklist[0]
        $worklist = @($worklist | Select-Object -Skip 1)
        if ($scanned.ContainsKey($target.Name.ToLowerInvariant())) { continue }
        $scanned[$target.Name.ToLowerInvariant()] = $true
        $deps = & $dumpbin /dependents $target.FullName 2>$null |
            Select-String -NotMatch "dumpbin|Image has|following file|^Checksum|^Copyright|^\s*$|^\s+\d+\s+"
        foreach ($line in $deps) {
            $name = ($line.Line -split "\s+")[-1].Trim()
            if ($name -notmatch "\.dll$") { continue }
            if ($staged.ContainsKey($name.ToLowerInvariant())) { continue }
            $found = $false
            foreach ($source in $sources) {
                $src = Join-Path $source $name
                if (Test-Path $src) {
                    Copy-Item $src $binDir -Force
                    $staged[$name.ToLowerInvariant()] = $true
                    $worklist += (Get-Item $src)
                    Write-Host "Bundled $name"
                    $found = $true
                    break
                }
            }
            # portability guard: CRT / OpenMP / CUDA imports must be staged, because
            # the build machine's System32 may satisfy them while target machines
            # lack the VC++ redistributable and never ship the CUDA runtime
            if (-not $found -and $name -match '^(vcruntime|msvcp|vcomp|concrt|vccorlib|cublas|cudart|nvrtc|cufft|cupti)') {
                $unresolved += "$($target.Name) -> $name"
            }
        }
    }
    if ($unresolved) {
        $unresolved | Select-Object -Unique | ForEach-Object { Write-Host "MISSING: $_" }
        throw "staged binaries import runtime DLLs that were not bundled (see MISSING lines above)"
    }
}

# launcher + docs
Copy-Item (Join-Path $PSScriptRoot "portable\start-server.bat") $stageRoot
Copy-Item (Join-Path $PSScriptRoot "portable\Start-Server.ps1") $stageRoot

@'
llamAmpere portable (Windows x64, CUDA)
========================================

1. Put one or more .gguf models into the models folder.
2. Double-click start-server.bat.
3. A browser window opens the chat UI at http://127.0.0.1:8080 once the
   server is ready. Keep the console window open while using the chat;
   close it to stop the server.

No model yet? Download one for your RTX 30-series GPU (8-24 GB) from:

  Qwen4-35B-A3B  24GB HQ:  https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-24GB-4.6bpw-GGUF
  Qwen4-35B-A3B  24GB 1M:  https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-24GB-1M-3.7bpw-GGUF
  Qwen4-35B-A3B  12GB:     https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-12GB-3.5bpw-GGUF
  Qwen4-35B-A3B  10GB:     https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-10GB-3.1bpw-GGUF
  Qwen4-35B-A3B   8GB:     https://huggingface.co/jakeatx/Qwen4-35B-A3B-ATX-8GB-2.9bpw-GGUF
  Inkling 2 Mini 24GB:     https://huggingface.co/jakeatx/Inkling-2-Mini-ATX-GGUF
  Qwen3.8 27B    24GB:     https://huggingface.co/jakeatx/qwen3.8-27b-Swift1.5-Uncensored-ATX-AI4
  Qwen3.8 27B    8-16GB:   https://huggingface.co/jakeatx/qwen3.8-27b-Swift1.5-Uncensored-ATX-AI2
  Full lineup: https://github.com/JakeATX/llamAmpere (README "Model Lineup")

Requirements: NVIDIA RTX 30-series GPU and a recent NVIDIA driver.
Requires Windows 10/11 x64. No installation needed - everything runs
from this folder.

The launcher starts llama-server with --preset auto and the newest .gguf
file in models\. Any extra arguments can be appended in start-server.bat.
'@ | Set-Content -Encoding ascii (Join-Path $stageRoot "README.txt")

@'
Drop your .gguf model files in this folder, then run ..\start-server.bat
(see README.txt in the parent folder for download links).
'@ | Set-Content -Encoding ascii (Join-Path $stageRoot "models\README.txt")

# --- sanity check: run from the staged folder with only its own DLLs on PATH ----

$stagedExe = Join-Path $binDir "llama-server.exe"
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $stagedExe
$psi.Arguments = "--version"
$psi.WorkingDirectory = $stageRoot
$psi.UseShellExecute = $false
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.EnvironmentVariables["PATH"] = "$binDir;$env:SystemRoot\System32"
$p = [System.Diagnostics.Process]::Start($psi)
if (-not $p.WaitForExit(60000)) {
    # a missing-DLL loader dialog blocks the process; do not leave it hanging
    $p.Kill()
    throw "sanity check timed out: llama-server.exe --version did not exit within 60s from the staged folder (missing DLL?)"
}
$stdout = $p.StandardOutput.ReadToEnd()
$stderr = $p.StandardError.ReadToEnd()
if ($p.ExitCode -ne 0) {
    Write-Host $stdout
    Write-Host $stderr
    throw "sanity check failed: llama-server.exe --version did not run from the staged folder (missing DLL?)"
}
Write-Host "Sanity check OK: $($stdout.Trim())"

# --- zip ------------------------------------------------------------------------

$outPath = Join-Path $OutputDirectory "$PackageName-v$version.zip"
if (Test-Path $outPath) { Remove-Item -Force $outPath }
Compress-Archive -Path $stageRoot -DestinationPath $outPath
Write-Host ""
Write-Host "Portable package: $outPath"
Write-Host ("Size: {0:N1} MB" -f ((Get-Item $outPath).Length / 1MB))