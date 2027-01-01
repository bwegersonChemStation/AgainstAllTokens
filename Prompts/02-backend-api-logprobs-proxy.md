# 02 — ASP.NET Core Minimal API: llama.cpp Proxy & Logprobs Normalizer

## Purpose

Provide a localhost-only API between the Angular frontend and the configured
local `llama.cpp` server. Keep upstream-specific log probability handling in
the API so the frontend receives linear probabilities and never performs log
math.

**Needs first:** the solution from `01-solution-architecture-and-aspire.md`.
**Produces:** `AgainstAllTokens.Api` and `AgainstAllTokens.Api.Tests`.

The API contract below is shared with `03-angular-token-visualizer-ui.md`. Agents working
on the two files at the same time must agree before changing it. The code behind it is
free to change.

## Configuration

- Read `LlamaServer:BaseUrl`, defaulting to `http://127.0.0.1:8080` when it is not set.
- Accept only full `http` or `https` addresses on this computer, without a user name or
  password, so that a mistyped address cannot send prompts elsewhere. Otherwise, the API
  stops at startup with a message that names `LlamaServer:BaseUrl` and says what to
  correct. Never repeat a password in that message.
- Accept a trailing slash or `/v1` in the address, and ignore it.
- Do not follow redirects from the server, and do not use a proxy to reach it. Either could
  send a prompt to another computer.
- The AppHost applies the same address rules in `05-aspire-model-selection.md`, so write
  them once in a form that both can use.

## Keeping other websites out

A website open in the browser can try to call the API. It must not be able to read answers
or start a generation:

- Never send CORS headers that allow other sites.
- Accept only requests with the JSON content type. Browsers ask for CORS permission before
  sending those from another site.
- Refuse requests whose host name is not `localhost`, a name ending in `.localhost`,
  `127.0.0.1`, or `[::1]`. A website can point its own name at this computer.

## API contract

### `GET /api/health`

Calls `GET {BaseUrl}/health` with a three-second timeout.

- The server answers with success: HTTP 200 and
  `{ "api": "healthy", "llamaServer": "healthy" }`.
- It fails, cannot be reached, or times out: HTTP 503 and
  `{ "api": "healthy", "llamaServer": "unavailable" }`. A server that is still loading a
  model answers with HTTP 503, so it also counts as unavailable.

### `POST /api/generate`

Request:

```json
{
  "systemPrompt": "Optional system instructions",
  "prompt": "User prompt",
  "temperature": 0.7,
  "maxTokens": 128,
  "topLogprobs": 5
}
```

Require a non-whitespace `prompt`, finite `temperature` from 0 through 2, whole-number
`maxTokens` from 1 through 1024, and whole-number `topLogprobs` from 1 through 20. The
ends of each range are valid.

Response:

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

- `fullText` is the answer only, without the reasoning.
- `probability` is `exp(logprob)`. Keep the raw `logprob` too.
- `model` is the name the server reports. If that ends in `.gguf`, remove the folders in
  front of it, because they can identify a person. Paths may use `/` or `\`. Keep other
  names whole, such as `organization/model`.
- `finishReason` is passed on from the server and can be null. `length` means that the
  answer stopped at a token limit.
- `bytes` and `reasoning` are explained under [Token handling](#token-handling).

### Errors

Every error is ProblemDetails with a `detail` that the page shows to the user.

| Situation | Status | `detail` |
| --- | --- | --- |
| A value is missing or out of range, or the body is unreadable or not JSON | 400, or 415 for another content type | What to provide, for a missing or out-of-range value. The server is not called |
| The server cannot be reached, or the connection breaks | 503 | The configured address, and to check that the server is running |
| The server does not finish within 10 minutes | 503 | The configured address, and that it timed out |
| The server answers with HTTP 503 | 503 | The address, the status, and the server's own message |
| The server answers with any other failure or a redirect | 502 | The same |
| The answer is not valid JSON, or lacks usable log probabilities | 502 | That the server or model may not support log probabilities |

- The server's own message is in `error.message`, or in `error` if that is text. Shorten it
  to 300 characters. Without one, give advice on what to check.
- In Development, ASP.NET Core turns an unreadable body into HTTP 500 unless told
  otherwise. It must be 400 in every environment.
- If the browser gives up on a request, cancel the call to the server too.

## Calling llama-server

Send `POST {BaseUrl}/v1/chat/completions` with `messages`, `temperature`, `max_tokens`,
`stream: false`, `logprobs: true`, and `top_logprobs`. Include a `system` message only when
`systemPrompt` is not blank. Always follow it with the `user` prompt.

The parts of the answer that matter:

```json
{
  "model": "C:\\models\\example.gguf",
  "choices": [{
    "finish_reason": "stop",
    "message": { "content": "4", "reasoning_content": "two plus" },
    "logprobs": { "content": [
      { "token": "4", "bytes": [52], "logprob": -0.1,
        "top_logprobs": [{ "token": "4", "bytes": [52], "logprob": -0.1 }] }
    ] }
  }]
}
```

- `reasoning_content` and `bytes` can be missing.
- Reject the answer with HTTP 502 if the model name, the message content, the token list,
  or any token's `top_logprobs` is missing. Do the same if any token or alternative has no
  text or a log probability that is missing, not finite, or above 0. Never return
  incomplete token data. Empty content, an empty token list, and an empty `top_logprobs`
  are valid.

## Token handling

**Characters split across tokens.** A token can hold only some of the UTF-8 bytes of a
character. The server then reports empty or replacement text, so use `bytes` when it is
present, and `token` otherwise.

- Decode the chosen tokens as one continuous sequence, so that a completed character
  appears on the token that finishes it. The tokens before it have empty text.
- Bytes that can never form a character become the replacement character `U+FFFD`.
- Decode each alternative by itself. If its bytes are not complete characters, its text is
  empty.
- Return `bytes` only when the token's text does not already stand for the same bytes.
  Otherwise, return null.

Example: an emoji with the bytes `F0 9F A6 99`, followed by `!`:

| Bytes from the server | `token` returned | `bytes` returned |
| --- | --- | --- |
| `[240, 159]` | empty | `[240, 159]` |
| `[166]` | empty | `[166]` |
| `[153]` | the emoji | `[153]` |
| `[33]` | `!` | null |

**Reasoning.** Some models think before they answer. The server returns the thinking in
`reasoning_content` and the answer in `content`, but lists the tokens of both together.
Set `reasoning` to true for every token before the answer:

- No `reasoning_content`, or a blank one: false for all tokens.
- Blank `content`: true for all tokens, because the model never reached its answer.
- Otherwise, join the text of all tokens and find the last place where the trimmed
  `content` occurs. Tokens that end at or before that place are reasoning. If it does not
  occur, mark none. A token with empty text gets the same value as the next token that has
  text, because it can hold the first bytes of the answer's first character.

Example: for the tokens `<think>`, `two`, ` plus`, `</think>`, `4`, with the content `4`
and the reasoning `two plus`, only `4` is not reasoning. If `content` is instead the whole
text and there is no `reasoning_content`, none are. For the tokens `a`, `b`, and the four
emoji tokens above, with the reasoning `ab`, only `a` and `b` are reasoning.

## Verification

Test the API through HTTP with a stand-in for the server, so that no `llama-server` is
needed. Cover:

- The request sent to the server, with and without a system prompt.
- Each limit, just inside and just outside its range, and unreadable bodies in both
  Development and Production.
- Probabilities of chosen and alternative tokens, and every token example above.
- Every row of the error table, including long, missing, and non-JSON server messages.
- Health when the server is up, down, and too slow.
- Addresses: trailing `/` and `/v1`, no `http://`, another computer, and a password that
  must not appear in the error.
- Redirects are not followed, and no proxy is used.
- Requests with another host name, or another content type, never reach the server.
- Model names with Windows and Linux paths, and names that are not paths.

Run the .NET tests with:

```powershell
dotnet test
```

## Where the original build differs

The trial rebuild found these gaps in the original API. They are requirements above, but
the original does not meet them yet:

- It does not check the host name of a request.
- It does not turn off proxies for calls to the server.
- When an answer follows reasoning and starts with a character split across tokens, it
  counts that character's first tokens as reasoning.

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
