# Portable Windows build (ZIP)

llamAmpere can be packaged as a self-contained Windows x64 ZIP that runs
without installation. It bundles `llama-server.exe` (CUDA build with the
embedded web chat UI) plus the NVIDIA runtime DLLs it needs, a launcher, and
an empty `models/` folder.

## Package layout

```
llamAmpere-portable-win-x64\
  bin\               llama-server.exe + bundled CUDA runtime DLLs
  models\            drop .gguf files here (launcher picks the newest one)
  start-server.bat   double-click to start the server and open the chat UI
  Start-Server.ps1   launcher logic
  README.txt
```

## Using a portable package

1. Unzip anywhere (any folder, USB stick, network share).
2. Put one or more `.gguf` models into `models\`.
3. Double-click `start-server.bat`.
4. The browser opens the chat UI at `http://127.0.0.1:8080` once the server
   is healthy. Keep the console window open while chatting; close it to stop
   the server.

If `models\` is empty the launcher prints Hugging Face download links that
match RTX 30-series VRAM budgets instead of failing.

Requirements: Windows 10/11 x64, NVIDIA RTX 30-series GPU with a recent
driver. Nothing else - no CUDA Toolkit or Visual Studio install needed on the
target machine.

## Building the package locally

From a checkout with the CUDA Toolkit and Visual Studio (2019 or 2022,
including the C++ workload) installed:

```powershell
./scripts/portable-windows.ps1
```

The script configures and builds `llama-server` (Release, `GGML_CUDA=ON`,
`CMAKE_CUDA_ARCHITECTURES=86`, `LLAMA_BUILD_UI=ON`), stages the portable
folder, sanity-checks that the staged `llama-server.exe --version` runs with
only the bundled DLLs on `PATH`, and writes
`dist\llamAmpere-portable-win-x64-v<version>.zip`.

Options:

| Option | Effect |
|--------|--------|
| `-SkipBuild` | reuse an existing build directory (`-BuildDirectory`) |
| `-BuildDirectory <path>` | build tree to use/create (default `build-portable`) |
| `-OutputDirectory <path>` | where the staged folder and ZIP are written (default `dist`) |
| `-Clean` | delete the build directory before configuring |

The bundled DLLs are chosen from the imports of the staged binaries (via
`dumpbin` when available), resolved iteratively against the local CUDA Toolkit
and the Visual C++ CRT / OpenMP redistributable directories shipped with Visual
Studio; otherwise a curated list (`cudart`, `cublas`, `cublasLt`, `cufft`,
`nvrtc`, plus all CRT and OpenMP DLLs) is copied. The script fails if a CRT,
OpenMP or CUDA import cannot be resolved, so the package stays runnable on
machines without the VC++ redistributable or a CUDA install.

## Building in CI

The `Portable Windows build` workflow (`.github/workflows/portable-windows.yml`)
is manual (`workflow_dispatch`). It runs the same script on a `windows-2022`
runner with CUDA 12.4 and uploads the ZIP as a workflow artifact.

## Server arguments

`start-server.bat` passes any extra arguments through to `llama-server`, e.g.:

```bat
start-server.bat --ctx-size 32768 --n-gpu-layers 99
```

The launcher adds `-m <newest model in models\>` and `--preset auto` itself.