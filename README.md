# AgainstAllTokens

A localhost token-probability visualizer using .NET Aspire, an ASP.NET Core
Minimal API, Angular, and a local `llama.cpp` server. Aspire can start the server
and lets you choose a model from its dashboard.
Output is colored by probability;
hover over or focus a token to inspect its alternatives, or click it to keep it
selected. Probabilities come
from the model's raw scores, before temperature and other sampling settings are
applied. Those settings affect which token is chosen, so the chosen token may not
be the most probable one. Probabilities are not guarantees of correctness.

## Requirements

- .NET 10 SDK or a later SDK capable of targeting .NET 10, and the .NET 10
  runtime.
- The [Aspire CLI](https://aspire.dev/get-started/install-cli/), including its
  local development certificate setup.
- Node.js compatible with Angular 22 and npm (see Angular's
  [version compatibility](https://angular.dev/reference/versions)).
- `llama-server.exe` from llama.cpp, and current drivers for your graphics card.
  See [Install llama-server](#install-llama-server).
- A local GGUF model with a suitable chat template.

The server version and model must support OpenAI-compatible chat completions
with `logprobs` and `top_logprobs`. AgainstAllTokens reports an upstream error
if the expected token data is missing; not every model or server supports it.
Consult the llama.cpp server documentation for supported options.

## Hardware profiles

- **RTX 4080 (16 GB VRAM, no NPU):** Not tested yet. Start with a 7B–14B quantized GGUF
  (`Q4_K_M` or `Q5_K_M`), `-ngl 99`, and `-c 8192`.
- **RTX 5080 + NPU:** Use the graphics card for everyday work, with the same
  settings. Qwen2.5-7B-Instruct (`Q4_K_M`) has run on this card with the winget
  build. The NPU is optional and suits small models; see
  [Run on an Intel NPU](#run-on-an-intel-npu-optional).

Aspire and the script both use `-ngl 99 -c 8192` by default. Actual GPU offload and
fit depend on the llama.cpp build, model, quantization, context, and available
VRAM; reduce GPU layers or context size, or choose a smaller model if allocation
fails. Neither guarantees GPU acceleration. To change these values, use the
[script](#start-llama-server-yourself).

## Install llama-server

The simplest option is winget:

```powershell
winget install llama.cpp
```

This installs the Vulkan build, which runs on NVIDIA cards without CUDA. Open a
new terminal afterward so that `llama-server` is found.

If the computer also has integrated graphics, list the devices and choose the
graphics card by name. `Vulkan0` is an example; use the name shown on your
computer. The setting lasts until you close the terminal.

```powershell
llama-server --list-devices
$env:LLAMA_ARG_DEVICE = "Vulkan0"
```

You can use another build instead, such as a CUDA one from the
[llama.cpp releases](https://github.com/ggml-org/llama.cpp/releases). Put it on
`PATH` or set `LlamaServer__ServerExe` to its path. The build must support
`--cors-origins`, which stops websites from calling the server. Aspire does not start
builds without it.

## Quick start

From the repository root in PowerShell:

1. Put one or more `.gguf` models in a folder named `Models` in your home folder, or
   name another folder:

   ```powershell
   $env:LlamaServer__ModelsDirectory = "<path-to-models-folder>"
   ```

2. If the computer also has integrated graphics, set `LLAMA_ARG_DEVICE` as shown in
   [Install llama-server](#install-llama-server).

3. Install frontend dependencies once, then start Aspire:

   ```powershell
   npm --prefix .\against-all-tokens-ui ci
   dotnet run --project .\AgainstAllTokens.AppHost
   ```

   Alternatively, open `AgainstAllTokens.sln` in Visual Studio and start
   `AgainstAllTokens.AppHost`.

4. Open the dashboard URL printed in the terminal. On `llama-server`, select
   **Choose model**, pick one, and then press **Start**.

5. Open the `frontend` link. The health indicator turns green within about 15 seconds
   after the model has loaded, and shows "Unavailable" until then. Test a prompt.

To switch models, choose another one and press **Restart**. Choosing alone does not
change the running model. The output on the page names the model that wrote it.

### Start with one command

This script replaces steps 2 and 3, and opens the dashboard for step 4:

```powershell
.\scripts\start-app.ps1
```

It opens the dashboard in your browser, already signed in. It also selects the NVIDIA
card if llama-server lists several devices, and offers the NPU if it finds an OpenVINO
build in `llama-openvino` in your home folder. Variables you have already set are kept.
Press Ctrl+C to stop everything.

| Option | Purpose |
| --- | --- |
| `-ModelPath <file>` | Start this model automatically |
| `-Device gpu` or `-Device npu` | Device for that model |
| `-GpuDevice <name>` | Graphics device, such as `Vulkan0` |
| `-OpenVinoDirectory <folder>` | Another folder to search for an OpenVINO build |
| `-NoBrowser` | Do not open the dashboard |

### Start a model automatically

Name a model before starting Aspire, and no choice is needed:

```powershell
$env:LlamaServer__ModelPath = "<path-to-model.gguf>"
dotnet run --project .\AgainstAllTokens.AppHost
```

You can still switch models in the dashboard. To return to the picker, clear it with
`$env:LlamaServer__ModelPath = $null`.

### Settings

Set these as environment variables in the AppHost terminal before starting it. The
AppHost does not read .NET user secrets.

| Variable | Purpose | Default |
| --- | --- | --- |
| `LlamaServer__ModelPath` | Model to start automatically | None |
| `LlamaServer__ModelsDirectory` | Folder to list, with its subfolders | `Models` in your home folder |
| `LlamaServer__ServerExe` | llama-server for the graphics card | `llama-server.exe` on `PATH` |
| `LlamaServer__NpuServerExe` | OpenVINO build of llama-server | None |
| `LlamaServer__Device` | `gpu` or `npu`, for automatic start | `gpu` |
| `LlamaServer__BaseUrl` | Address of a server you start yourself | None |

Aspire does not pass other `LLAMA_ARG_*` variables to llama-server, because leftover
values can stop it. Use the script if you need them.

### If llama-server does not start

Select `llama-server` in the dashboard and open its console logs, then choose another
model or correct the setting and press **Start** again. Files that are still downloading,
`mmproj` files, and split models with missing parts are not listed.

If the AppHost is ended abruptly and a llama-server keeps running, find it with
`Get-Process llama-server` and stop it by its id with `Stop-Process -Id <id>`.

### Start llama-server yourself

Use the script for other ports, context sizes, or GPU layers. In a separate terminal:

```powershell
.\scripts\start-llama-server.ps1 -ModelPath "<path-to-model.gguf>"
```

Then give Aspire the server's address, which is needed even for the default port:

```powershell
$env:LlamaServer__BaseUrl = "http://127.0.0.1:8080"
dotnet run --project .\AgainstAllTokens.AppHost
```

Aspire then does not add its own `llama-server`. Use a full address including `http://`.
A trailing `/v1` is accepted and ignored. Only addresses on this computer are accepted,
so that prompts cannot be sent elsewhere by mistake.

The script binds to `127.0.0.1` and accepts `-Port`, `-ContextSize`, `-GpuLayers`, and
`-ServerExe`. It also stops other websites from calling the server through your browser,
if your build supports `--cors-origins`; otherwise it shows a warning.

If Windows reports that running scripts is disabled, allow it for the current terminal
only, then run the script again:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned
```

### Run on an Intel NPU (optional)

An NPU leaves the graphics card free, but it suits small models. The winget build
cannot use it. Download the Windows OpenVINO build, whose file name contains
`win-openvino`, from the
[llama.cpp releases](https://github.com/ggml-org/llama.cpp/releases) and extract
it. Install the current Intel NPU driver separately.

Then name that build before starting Aspire:

```powershell
$env:LlamaServer__NpuServerExe = "<path-to-openvino-build>\llama-server.exe"
dotnet run --project .\AgainstAllTokens.AppHost
```

**Choose model** now also asks for a device. Aspire sets the OpenVINO options and a
context of 1024 tokens, which the prompt and the answer share. The first start can take
longer while the model is compiled for the NPU, and switching back to the graphics card
took about 20 seconds in one test.

To start it with the script instead, use a new terminal. A leftover `LLAMA_ARG_DEVICE`
that names a graphics card stops this build:

```powershell
$exe = "<path-to-openvino-build>\llama-server.exe"
$env:LLAMA_ARG_DEVICE = $null
$env:GGML_OPENVINO_DEVICE = "NPU"
$env:GGML_OPENVINO_NPU_CONFIG = "NPU_COMPILER_TYPE=PLUGIN"
& $exe --list-devices
.\scripts\start-llama-server.ps1 -ModelPath "<path-to-model.gguf>" -ServerExe $exe -ContextSize 1024
```

The device list should mark the NPU as `(selected)`.

- If you see `Option 'NPU_COMPILER_DYNAMIC_QUANTIZATION' is not supported`, check
  that `GGML_OPENVINO_NPU_CONFIG` is set as shown if you use the script. The server may still say that
  it is listening after this error, but the model has failed to run.
- Warnings that Flash Attention is not supported did not prevent it from working.

This setup ran Llama-3.2-1B-Instruct (`Q4_K_M`) on a Core Ultra 9 275HX, with
token colors, probabilities, and alternatives all shown. llama.cpp has not
validated that processor's NPU, so results on similar hardware may vary.
See the [llama.cpp OpenVINO guide](https://github.com/ggml-org/llama.cpp/blob/master/docs/backend/OPENVINO.md)
for supported hardware, models, and settings.

## Security

The application has no authentication and is intended for trusted local use.
Do not expose its services to untrusted networks or commit models, private
prompts, model output, or credentials.

## Project layout

- `AgainstAllTokens.AppHost/`: local orchestration and the model picker.
- `AgainstAllTokens.ServiceDefaults/`: health and OpenTelemetry defaults.
- `AgainstAllTokens.Api/`: health and generation endpoints.
- `AgainstAllTokens.Api.Tests/`: API integration tests.
- `AgainstAllTokens.AppHost.Tests/`: model picker tests, which start Aspire.
- `AgainstAllTokens.FakeLlamaServer/`: stand-in for llama-server in those tests.
- `against-all-tokens-ui/`: Angular interface and development proxy.
- `scripts/`: launchers for the app and for a separate llama-server.
- `Prompts/`: numbered files that specify the app, and reusable review prompts.
- `Prompt.Temp/`: working files such as plans and review reports. Git ignores it.

Run API and model picker tests with `dotnet test .\AgainstAllTokens.sln` and frontend tests with
`npm --prefix .\against-all-tokens-ui test -- --watch=false`.

## License

See [LICENSE](LICENSE).
