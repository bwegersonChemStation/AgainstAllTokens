# AgainstAllTokens

A localhost token-probability visualizer using .NET Aspire, an ASP.NET Core
Minimal API, Angular, and a separately running `llama.cpp` server.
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
- A CUDA-enabled `llama-server.exe`, NVIDIA drivers compatible with that build,
  and a local GGUF model with a suitable chat template. Put the executable on
  `PATH` or supply its path using `-ServerExe`.

The server version and model must support OpenAI-compatible chat completions
with `logprobs` and `top_logprobs`. AgainstAllTokens reports an upstream error
if the expected token data is missing; not every model or server supports it.
Consult the llama.cpp server documentation for supported options.

## Hardware profiles

- **RTX 4080 (16 GB VRAM, no NPU):** Start with a 7B–14B quantized GGUF
  (`Q4_K_M` or `Q5_K_M`), `-ngl 99`, and `-c 8192`.
- **RTX 5080 + NPU:** Use the same CUDA-accelerated server and `-ngl 99`.
  An NPU is not required for llama-server or logprobs on either machine.

The script defaults correspond to `-ngl 99 -c 8192`. Actual GPU offload and
fit depend on the CUDA build, model, quantization, context, and available VRAM;
reduce GPU layers or context size, or choose a smaller model if allocation
fails. The script does not guarantee GPU acceleration.

## Quick start

From the repository root in PowerShell:

1. Start a CUDA build of llama-server in a separate terminal. Replace the
   placeholder with your local model path:

   ```powershell
   .\scripts\start-llama-server.ps1 -ModelPath "<path-to-model.gguf>"
   ```

   The script binds to `127.0.0.1` and accepts `-Port`, `-ContextSize`,
   `-GpuLayers`, and `-ServerExe` overrides. It also stops other websites from
   calling the server through your browser, if your llama-server build supports
   `--cors-origins`; otherwise it shows a warning.

   If Windows reports that running scripts is disabled, allow it for the current
   terminal only, then run the script again:

   ```powershell
   Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned
   ```

2. In another terminal, install frontend dependencies once, then start Aspire:

   ```powershell
   npm --prefix .\against-all-tokens-ui ci
   dotnet run --project .\AgainstAllTokens.AppHost
   ```

   Alternatively, open `AgainstAllTokens.sln` in Visual Studio and start
   `AgainstAllTokens.AppHost`.

3. Open the Aspire dashboard URL printed in the terminal, then its frontend
   endpoint. Verify the Angular health indicator turns green and test a prompt.
   The Angular dev server proxies `/api` requests to the API on the same origin.

### Override the server URL

The default `LlamaServer:BaseUrl` is `http://127.0.0.1:8080`. For another
port, start the script with the matching `-Port` and set the environment
variable in the AppHost terminal before starting it:

```powershell
$env:LlamaServer__BaseUrl = "http://127.0.0.1:8081"
dotnet run --project .\AgainstAllTokens.AppHost
```

Use a full address including `http://`. A trailing `/v1` is accepted and ignored.
The API stops at startup with an explanation if the address is invalid. The
AppHost does not read .NET user secrets, so use the environment variable.

The application has no authentication and is intended for trusted local use.
Do not expose its services to untrusted networks or commit models, private
prompts, model output, or credentials.

## Project layout

- `AgainstAllTokens.AppHost/`: local orchestration.
- `AgainstAllTokens.ServiceDefaults/`: health and OpenTelemetry defaults.
- `AgainstAllTokens.Api/`: health and generation endpoints.
- `AgainstAllTokens.Api.Tests/`: API integration tests.
- `against-all-tokens-ui/`: Angular interface and development proxy.
- `scripts/`: local server launcher.
- `Prompts/`: planning and implementation notes.

Run API tests with `dotnet test .\AgainstAllTokens.sln` and frontend tests with
`npm --prefix .\against-all-tokens-ui test -- --watch=false`.

## License

See [LICENSE](LICENSE).
