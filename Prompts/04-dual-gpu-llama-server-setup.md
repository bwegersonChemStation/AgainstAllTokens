# 04 — Dual-GPU llama-server Setup

This is the route for starting llama-server yourself. It needs `LlamaServer:BaseUrl`, even
on the default port. By default Aspire starts the server; see
`05-aspire-model-selection.md`.

## Verified implementation

- Launcher: `scripts\start-llama-server.ps1`.
- Setup, hardware guidance, quick start, and configuration override:
  `README.md`.
- The launcher requires an existing `.gguf` model and accepts `-Port`
  (default `8080`), `-ContextSize` (`8192`), `-GpuLayers` (`99`), and
  `-ServerExe` (`llama-server.exe` on `PATH`, or an explicit executable path).
- It binds the server to `127.0.0.1`, passes model, port, GPU layer count, and
  context size to llama-server, and reports nonzero server exit codes.
  The context option and value are separate arguments (`-c 8192`), as required
  by llama.cpp's argument parser.
- It passes `--cors-origins localhost` when the build supports that option, so that
  websites cannot call the server. Otherwise it shows a warning and still starts.
- `README.md` documents both Windows hardware profiles, llama-server installation,
  frontend installation, AppHost startup, health verification, and the
  `LlamaServer__BaseUrl` override.
- `.gitignore` excludes `*.gguf` models.

## Verification

- A fake executable verified default and overridden arguments, model paths
  containing spaces, missing or non-GGUF model errors, and nonzero server
  exit handling.
- `dotnet run --project .\AgainstAllTokens.AppHost --no-build` reached the
  Aspire dashboard; the check was stopped afterward.
- Later runs on the laptop used the Vulkan and OpenVINO builds, not CUDA. The RTX 4080
  workstation has not been tested.
  Confirm `logprobs` and `top_logprobs` support on the chosen server and model.

## Status

- [DONE] Added the executable override and preserved loopback-only server binding.
- [DONE] Documented both GPU profiles, setup, launch, and URL override.
- [DONE] Ignored GGUF model files and checked that none are tracked.
- [DONE] Verified launcher argument forwarding and error handling with a fake
  executable.
- [DONE] Checked AppHost startup through the Aspire dashboard; real GPU and
  end-to-end verification remain for the RTX 4080 workstation.
