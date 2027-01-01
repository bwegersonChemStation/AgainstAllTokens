# AgainstAllTokens

A localhost learning tool for exploring generated token log probabilities from
a separately running `llama.cpp` server. Output is colored by probability;
hover, focus, or click a token to inspect its alternatives. Probabilities reflect
the server's sampling settings and are not guarantees of correctness.

## Requirements

- .NET 10 SDK or a later SDK capable of targeting .NET 10, and the .NET 10
  runtime.
- The [Aspire CLI](https://aspire.dev/get-started/install-cli/), including its
  local development certificate setup.
- Node.js compatible with Angular 22 and npm (see Angular's
  [version compatibility](https://angular.dev/reference/versions)).
- A CUDA-enabled `llama-server.exe` on `PATH`, NVIDIA drivers compatible with
  that build, and a local GGUF model with a suitable chat template.

The server version and model must support OpenAI-compatible chat completions
with `logprobs` and `top_logprobs`. AgainstAllTokens reports an upstream error
if the expected token data is missing; not every model or server supports it.
See the [llama.cpp server documentation](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md).

## Run locally

1. In PowerShell, start a CUDA build of llama-server in a separate terminal:

   ```powershell
   .\scripts\start-llama-server.ps1 -ModelPath "C:\path\to\model.gguf"
   ```

   Optional parameters are `-Port 8080`, `-ContextSize 8192`, and
   `-GpuLayers 99`. The server binds to loopback. `99` requests offload of up to
   99 layers; available VRAM, model size, quantization, and context size determine
   whether it fits. On an RTX 4080 (16 GB) or RTX 5080, reduce GPU layers or
   context size, or use a smaller quantized model if allocation fails. A CUDA
   build and compatible drivers are required; the script cannot guarantee GPU
   acceleration or that a particular model fits either card.

2. Install frontend dependencies:

   ```powershell
   npm --prefix .\against-all-tokens-ui ci
   ```

3. Run Aspire:

   ```powershell
   aspire run --apphost .\AgainstAllTokens.AppHost\AgainstAllTokens.AppHost.csproj
   ```

   Open the Aspire dashboard URL printed in the terminal, then open the frontend
   endpoint shown there. Aspire starts the API and frontend; the Angular dev
   server proxies `/api` requests to the API on the same origin.

The default server URL is `http://127.0.0.1:8080`. To use another address,
set `LlamaServer__BaseUrl` in the AppHost environment before starting it:

```powershell
$env:LlamaServer__BaseUrl = "http://127.0.0.1:8081"
aspire run --apphost .\AgainstAllTokens.AppHost\AgainstAllTokens.AppHost.csproj
```

The application has no authentication and is intended for trusted local use.
Do not expose its services to untrusted networks or commit private prompts,
model output, or credentials.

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
