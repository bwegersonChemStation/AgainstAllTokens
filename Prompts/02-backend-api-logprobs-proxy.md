# 02 — ASP.NET Core Minimal API: llama.cpp Proxy & Logprobs Normalizer

## Purpose

Provide a localhost-only API between the Angular frontend and the configured
local `llama.cpp` server. Keep upstream-specific log probability handling in
the API so the frontend receives linear probabilities and never performs log
math.

## Verified implementation

Platform: ASP.NET Core Minimal API on .NET 10 (`net10.0`).
Implementation: `AgainstAllTokens.Api\Program.cs` and
`AgainstAllTokens.Api\LlamaServerAddress.cs`.
Tests: `AgainstAllTokens.Api.Tests\GenerationTests.cs`.

### Configuration and health

- Read `LlamaServer:BaseUrl`, defaulting to `http://127.0.0.1:8080`.
- Accept only addresses on this computer, without a user name or password, so that a
  mistyped address cannot send prompts elsewhere. Do not repeat a password in the error.
- Accept a trailing slash or `/v1` in the address, and ignore it.
- Do not follow redirects from the server.
- `GET /api/health` reports the API as healthy and probes `GET {BaseUrl}/health`.
  It returns HTTP 200 when the upstream responds successfully, or HTTP 503 with
  `llamaServer: unavailable` when the upstream fails or the probe times out.
- The upstream health probe has a three-second timeout.

### Generation request and upstream call

`POST /api/generate` accepts JSON fields:

```json
{
  "systemPrompt": "Optional system instructions",
  "prompt": "User prompt",
  "temperature": 0.7,
  "maxTokens": 128,
  "topLogprobs": 5
}
```

- Require a non-whitespace `prompt`, finite `temperature` from 0 through 2,
  `maxTokens` from 1 through 1024, and `topLogprobs` from 1 through 20.
  Invalid values return HTTP 400 ProblemDetails without calling the server.
- Send non-streaming `POST {BaseUrl}/v1/chat/completions` with `logprobs: true`
  and `top_logprobs` set to the request's `topLogprobs`.
- Include a `system` message only when `systemPrompt` is non-null and
  non-whitespace; always follow it with the `user` prompt.
- Allow up to 10 minutes for a generation before treating it as timed out.

### Response and error behavior

Return the assistant text, model name, finish reason, and tokens in this JSON shape:

```json
{
  "fullText": "Generated text",
  "model": "model name",
  "finishReason": "stop",
  "tokens": [
    {
      "token": "text",
      "logprob": -0.5,
      "probability": 0.6065306597,
      "bytes": null,
      "reasoning": false,
      "alternatives": [
        { "token": "other", "logprob": -1.0, "probability": 0.3678794412, "bytes": null }
      ]
    }
  ]
}
```

For each chosen and alternative token, preserve the raw `logprob` and calculate
`probability` as `Math.Exp(logprob)`. Reject unsupported or malformed upstream
responses with ProblemDetails rather than returning incomplete token data.

- `bytes` holds the raw UTF-8 bytes only when a token is part of a character. The
  completed character appears on the token that finishes it.
- `model` is the file name only when the server reports a path to a `.gguf` file.
- `finishReason` is passed on from the server and can be null. `length` means that the
  answer stopped at a token limit.
- `reasoning` is true for tokens that precede the answer when the server returns
  `reasoning_content`.

- Invalid or unreadable requests: HTTP 400 ProblemDetails.
- Unreachable or timed-out upstream: HTTP 503 ProblemDetails with the configured
  base URL and a corrective action.
- Non-success upstream status: HTTP 502 ProblemDetails, except upstream HTTP
  503 remains HTTP 503. The detail includes the configured base URL, upstream
  status, and the upstream error message when there is one, or otherwise a
  corrective action.
- Invalid `LlamaServer:BaseUrl`: the API stops at startup with an explanation.
- No authentication, cloud API keys, or personal/corporate account identifiers
  are part of this localhost API.

## Verification

`AgainstAllTokens.Api.Tests` uses an in-memory upstream handler; tests do not
require a running llama-server. Coverage verifies request forwarding,
conditional system messages, control validation and accepted range endpoints,
chosen/alternative probability conversion, health status, and upstream errors.

Run the solution tests with:

```powershell
dotnet test
```

## Status

- [DONE] Verified `/api/health` reports API state and configured upstream
  reachability.
- [DONE] Verified request validation and chat-completions payload, including
  conditional system message and top-logprob setting.
- [DONE] Verified response shape and `Math.Exp` normalization for chosen and
  alternative tokens.
- [DONE] Added actionable configured-URL details for upstream failures and
  covered upstream error handling with ProblemDetails tests.
- [DONE] API tests passed: 46 passed, 0 failed.
- [DONE] Confirmed the API remains localhost-focused without authentication,
  cloud API keys, emails, or hard-coded credentials.
