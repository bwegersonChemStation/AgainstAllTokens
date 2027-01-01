# 04 — Dual-GPU llama-server Setup

"Dual-GPU" means two computers with different graphics cards, not two cards in one
computer. Both are listed in `00-handoff-overview.md`.

**Needs first:** the working app, including `05-aspire-model-selection.md`.
**Produces:** `scripts/start-llama-server.ps1` and `README.md`.

## Script for a separate server

`scripts/start-llama-server.ps1` is the route for starting llama-server yourself. It needs
`LlamaServer:BaseUrl`, even on the default port. By default Aspire starts the server; see
`05-aspire-model-selection.md`.

| Option | Purpose | Default |
| --- | --- | --- |
| `-ModelPath` | Model to load, required | None |
| `-Port` | Port to listen on | 8080 |
| `-ContextSize` | Context size in tokens | 8192 |
| `-GpuLayers` | Layers to put on the graphics card | 99 |
| `-ServerExe` | A name on `PATH`, or a path | `llama-server.exe` |

- Work in Windows PowerShell 5.1 and in PowerShell 7.
- Stop with a clear message if the model does not exist or is not a `.gguf` file, or if the
  executable is not found.
- Run `llama-server -m <model> --host 127.0.0.1 --port <port> -ngl <layers> -c <size>`.
  Always bind to `127.0.0.1`. Pass each option and its value as separate arguments, so that
  paths with spaces work.
- Add `--cors-origins localhost` when the build's `--help` lists that option, so that
  websites cannot call the server. Otherwise show a warning and still start.
- Report a nonzero exit code from the server as an error.

## README

Write it for someone who has never seen the app. It must cover:

1. **What the app does.** Say that probabilities come from the model's raw scores, before
   temperature and other sampling settings, so the chosen token may not be the most
   probable one. They are not guarantees of correctness.
2. **Requirements:** the .NET SDK, the Aspire CLI with its development certificate, Node.js
   and npm, llama-server, current graphics drivers, and a GGUF chat model. Not every model
   or server returns log probabilities.
3. **Hardware profiles:** both computers, with `-ngl 99 -c 8192` and a 7B–14B model
   (`Q4_K_M` or `Q5_K_M`) as a starting point for 16 GB of graphics memory. Say what to
   reduce if it does not fit, and which hardware was really tested.
4. **Installing llama-server:** `winget install llama.cpp` installs the Vulkan build, which
   runs on NVIDIA cards without CUDA. Open a new terminal afterward. If the computer also
   has integrated graphics, find the card with `llama-server --list-devices` and set
   `LLAMA_ARG_DEVICE` to its name. Other builds work if they support `--cors-origins`.
5. **Quick start:** put models in the `Models` folder in the home folder, install the
   page's packages with `npm ci`, start the AppHost, choose a model in the dashboard, press
   **Start**, and open the page. Say how to switch models, and that choosing alone changes
   nothing.
6. **Starting with one command:** `start-app.ps1` and its options, from `05`.
7. **Settings:** the table from `05`, as environment variables set in the terminal before
   starting. Include how to start a model automatically and how to return to the picker.
   Say that other `LLAMA_ARG_*` variables are not passed on.
8. **Starting llama-server yourself:** this script, then `LlamaServer__BaseUrl`.
9. **Intel NPU (optional):**
   - It suits small models and leaves the graphics card free. The winget build cannot use
     it. Download the Windows OpenVINO build from the llama.cpp releases, and install the
     NPU driver separately.
   - Set `LlamaServer__NpuServerExe`. The context is 1024 tokens, shared by the prompt and
     the answer, and the first start can take longer.
   - To use the script instead, remove `LLAMA_ARG_DEVICE`, set `GGML_OPENVINO_DEVICE=NPU`
     and `GGML_OPENVINO_NPU_CONFIG=NPU_COMPILER_TYPE=PLUGIN`, and pass `-ContextSize 1024`.
     Without the second variable, an error about `NPU_COMPILER_DYNAMIC_QUANTIZATION`
     appears, and the model fails although the server says it is listening.
10. **Problems:** where to find the server's log in the dashboard, which files the list
    leaves out, how to find and stop a llama-server left running, and how to allow scripts
    for the current terminal with `Set-ExecutionPolicy -Scope Process RemoteSigned`.
11. **Security:** no authentication, for trusted local use only. Do not commit models,
    prompts, or answers.
12. **Project layout, test commands, and license.**

Check the llama.cpp details against its current documentation, because they change.

## Verification

- Test the script on Windows, or with PowerShell 7 elsewhere, using a fake executable: default and changed options, a model path with
  spaces, a missing model, a file that is not `.gguf`, a build without `--cors-origins`, and
  a nonzero exit code.
- Follow the README's quick start exactly as written on a real computer. Name the computer.
- Confirm that `logprobs` and `top_logprobs` are returned by the chosen server and model.

## Status

- [DONE] Added the executable override and preserved loopback-only server binding.
- [DONE] Documented both GPU profiles, setup, launch, and URL override.
- [DONE] Ignored GGUF model files and checked that none are tracked.
- [DONE] Verified launcher argument forwarding and error handling with a fake
  executable.
- [DONE] Checked AppHost startup through the Aspire dashboard; real GPU and
  end-to-end verification remain for the RTX 4080 workstation.
