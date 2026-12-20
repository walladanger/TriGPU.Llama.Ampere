# Three GPU model system

This configuration is for a host with two RTX 3090 GPUs and one RTX 4070 GPU.
It treats the RTX 3090 cards as a matched pool and the RTX 4070 as an independent model slot.

## Modes

| Mode | RTX 3090 at CUDA0 | RTX 3090 at CUDA1 | RTX 4070 at CUDA2 |
| --- | --- | --- | --- |
| Three models | One model | One model | One model |
| Paired large model | One model, layer split across both cards | One model, layer split across both cards | One model |
| Paired Qwen4 throughput | One Qwen4 replica | One Qwen4 replica | One model |

The RTX 4070 must not be placed in a model split with either RTX 3090. It has different hardware, 12 GB of VRAM, and a different PCIe link. It remains available for an independent smaller model.

## Featured defaults

`presets/three-gpu-featured.example.ini` makes the README's featured profiles available to the router:

- Qwen4-35B-A3B 24 GB on either RTX 3090 using its zero-flag 24 GB defaults.
- Qwen4-35B-A3B dual-3090 replica serving and a paired large-model layer split.
- Qwen3.8-27B with `24dense` on an RTX 3090.
- Inkling 2 Mini with `24ink` on an RTX 3090.
- Qwen4-35B-A3B 12 GB with `12qwen4` as an optional RTX 4070 profile.
- Qwen3.8-27B with `12dense` as the preferred 4070 profile while it drives the desktop.

Both RTX 4070 profiles set `fit-target = 2048`, preserving 2 GiB of VRAM for Windows compositing, displays, and ordinary desktop use. The runner may reduce context or cache allocation to honor that margin.

The file is a template and does not download model weights. It deliberately starts all models unloaded. The application must present each download with its source, file size, required sidecars, destination, and free-space check before it begins.

## Start the router

Copy the template to a stable folder, set paths to existing files under `D:\MODELS`, then run:

```powershell
llama.exe service start --models-max 3 --models-preset D:\llamAmpere\three-gpu-featured.ini
```

Use the Models screen to load at most one mutually exclusive 3090 profile group at a time. The planned Hardware page will enforce those conflicts and read the actual device identity before loading a model.

## Verification

Before enabling a profile, run:

```powershell
llama-server.exe --list-devices
nvidia-smi --query-gpu=index,name,uuid,pci.bus_id,memory.total --format=csv
```

The expected mapping is CUDA0 = 3090 at `01:00.0`, CUDA1 = 3090 at `03:00.0`, and CUDA2 = 4070 at `07:00.0`. Do not apply the template unchanged if the mapping differs.
