You are conducting an **adversarial security, correctness, and architecture review** of the **AgainstAllTokens** repository (`.NET Aspire` + `ASP.NET Core Minimal API` + `Angular` + local `llama.cpp`).

Assume the code has subtle bugs, broken edge cases, and incomplete error handling until you prove otherwise. Do **not** edit any other file. Save your report to `Prompt.Temp/code-review.md` at the repository root, creating the folder if it is missing; git ignores it on purpose. If you cannot write files, return the report as Markdown. Produce a prioritized findings report (`Critical`, `High`, `Medium`, `Low`) with exact file paths, line numbers, reproduction scenarios, and minimal recommended fixes.

Inspect the entire repo and actively try to break these areas:

### 1. Privacy, Leakage & Scope Creep
- Search the entire repo (source, tests, scripts, `Prompts/`, `README.md`, comments) for any personal names, usernames, emails, corporate affiliations, hardcoded local absolute paths (e.g., `C:\Users\...`), or accidental cloud API keys/tokens.
- Verify no authentication stubs, rate limiters, demo presets, or sortable alternatives tables snuck into v1.

### 2. Aspire Orchestration & Proxy Wiring
- Check `AgainstAllTokens.AppHost/Program.cs` and `against-all-tokens-ui/proxy.conf.cjs`:
  - Does `/api/**` reliably proxy to `API_HTTP` in both CLI (`dotnet run`) and Visual Studio launch profiles?
  - Are there any hardcoded ports (the API's documented fallback to 8080 is intentional), HTTPS/HTTP mismatch issues, or CORS fallbacks masking a broken proxy?
  - Does `LlamaServer:BaseUrl` propagate properly if set as an environment variable? Is an address on another computer rejected by both the AppHost and the API? Is there a trailing-slash bug when concatenating `{BaseUrl}/v1/chat/completions`?

- Check `AgainstAllTokens.AppHost/LlamaServer.cs` and `LlamaServerResource.cs` against `Prompts/05-aspire-model-selection.md`:
  - Can a prompt reach a server Aspire did not start when `LlamaServer:BaseUrl` is not set?
  - Can a launch mix two choices, or inherit `LLAMA_ARG_*` or OpenVINO settings from the terminal?
  - Can a submitted model name reach a file outside the models folder?
  - Does the picker still work after a missing model, a missing executable, or a crash while loading?
  - Is the llama-server process always stopped with the AppHost?

### 3. Backend API (`AgainstAllTokens.Api`) — Try to Break It
- **Input validation bypasses:** What happens with empty/whitespace-only `prompt`, negative or `NaN` `temperature`, `maxTokens = 0` or `99999`, `topLogprobs = 0` or `50`, or malformed JSON?
- **`llama.cpp` response edge cases:**
  - What if `llama-server` returns `logprobs: null`, empty `content`, or a token with `top_logprobs` missing the chosen token?
  - What if a model emits multi-byte UTF-8, emojis, `\n`, `\t`, or leading spaces—does token concatenation preserve exact text?
  - Does `Math.Exp(logprob)` handle `-Infinity`, `NaN`, or very large negative values safely without throwing JSON serialization errors?
- **Failure modes:** What happens if `llama-server` is offline, hangs past timeout, returns HTTP 400/500 with non-JSON body, or returns a valid 200 with an OpenAI-style `error` object? Does the API always return clean `ProblemDetails` without leaking stack traces?
- **Unit tests (`AgainstAllTokens.Api.Tests`):** Are tests actually exercising real failure paths and boundary values, or just happy-path mocks?

### 4. Angular UI (`against-all-tokens-ui`) — Try to Break It
- **XSS / Rendering safety:** Are model-generated tokens rendered strictly via Angular text interpolation (`{{ token.token }}`) and never `[innerHTML]`? (Try mentally feeding `<script>alert(1)</script>` as a model token.)
- **Whitespace & layout bugs:** Do leading spaces, consecutive spaces, and newlines render visibly and copy-paste cleanly? Do zero-width/newline tokens break hover/click hitboxes?
- **Confidence threshold gaps:** Are there boundary bugs around `0.30` and `0.70` (e.g., `0.699` falling through a gap with no color)?
- **State & UX bugs:** What happens if the user double-clicks **Generate**, changes sliders while a request is in flight, receives a 503 `ProblemDetails`, or gets 1,000 tokens back?

### 5. `scripts/start-llama-server.ps1` & Dual-Machine Portability
- Does the script fail cleanly if `llama-server.exe` is missing from `PATH` or `-ModelPath` contains spaces?
- Is it bound strictly to `127.0.0.1` (not `0.0.0.0`)?
- Is anything specific to one computer, such as a hardcoded path or device name? Judge portability separately from testing: only the laptop (RTX 5080 + NPU) has been tested.

### Output Format
1. **Build/Test Verification:** Run `dotnet test`, `dotnet build AgainstAllTokens.AppHost`, and `npm run build` (in `against-all-tokens-ui/`) and report exact pass/fail results.
2. **Findings Table:** Severity | Area | File:Line | Issue | Concrete Fix.
3. **Top 3 Things to Fix Before Pushing Publicly.**