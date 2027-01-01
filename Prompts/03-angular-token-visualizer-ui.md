# 03 — Angular Token Probability Visualizer UI

## Purpose

Build the localhost learning interface for generating text through the API and
inspecting each returned token's probability and alternatives. Keep API calls
same-origin and leave log-probability conversion to the backend.

## Platform and versions

- Angular 22 with standalone components and signals, TypeScript 6.0, and RxJS 7.8.
- `@angular/build` for builds and the development server, and Vitest 5 with jsdom 31 for
  tests.
- npm, and a Node.js version that Angular 22 supports.

`package-lock.json` is the source of truth for exact versions.

## Verified component paths

Paths below are relative to the repository root:

- Angular application and generation logic:
  `against-all-tokens-ui\src\app\app.ts`
- Controls, health status, token output, and inline error:
  `against-all-tokens-ui\src\app\app.html`
- Controls, responsive layout, confidence colors, and token styling:
  `against-all-tokens-ui\src\app\app.css`
- Modular token inspector component and probability helpers:
  `against-all-tokens-ui\src\app\token-inspector.ts`
- Inspector markup and ranked alternatives:
  `against-all-tokens-ui\src\app\token-inspector.html`
- Inspector presentation and probability bars:
  `against-all-tokens-ui\src\app\token-inspector.css`
- Angular UI tests:
  `against-all-tokens-ui\src\app\app.spec.ts`
- Same-origin development proxy:
  `against-all-tokens-ui\proxy.conf.cjs`, enabled by
  `against-all-tokens-ui\angular.json`.

## API contract and controls

- Call `/api/health` and `/api/generate` with root-relative `fetch` URLs. The
  Angular development proxy forwards `/api/**` to Aspire's `API_HTTP` endpoint;
  do not hard-code API ports or add browser CORS configuration.
- Send the API request DTO: `systemPrompt`, `prompt`, `temperature`,
  `maxTokens`, and `topLogprobs`.
- Consume the API response DTO: `fullText`, `model`, `finishReason`, and `tokens`;
  each token contains `token`, `logprob`, `probability`, `bytes`, `reasoning`, and
  `alternatives`, whose entries have `token`, `logprob`, `probability`, and `bytes`.
  `02-backend-api-logprobs-proxy.md` defines these fields.
- The optional system prompt defaults to empty. Prompt is required and Generate
  is disabled while it is empty or whitespace.
- Controls default to temperature `0.7`, max tokens `128`, and top logprobs `5`.
  Their ranges are temperature `0.0–2.0` with step `0.1`, max tokens `1–1024`,
  and top logprobs `1–20`.
- Generation is non-streaming. Show a generating state while awaiting the
  response and display the API ProblemDetails `detail` inline on failure.
- Poll `/api/health` every 15 seconds for the server status and refresh it after generation.

## Token output and inspector

- Render response tokens in array order using their original token text.
  Preserve spaces and newlines with `white-space: pre-wrap`; keep whitespace-only
  tokens keyboard-selectable and visibly distinguishable.
- Apply confidence classes by probability: green for `>= 0.70`, amber for
  `>= 0.30` and `< 0.70`, and red for `< 0.30`.
- Hovering, focusing, or clicking a token selects it for the separate
  `TokenInspector` component. Display whitespace markers (`·`, `↵`, `⇥`) where
  useful, the rounded probability percentage (exact value in a tooltip), and the
  raw logprob. A clicked token stays selected until it is clicked again.
- Mark newline, empty, and partial-character tokens visibly without adding the
  marker to copied text.
- Show reasoning tokens in a separate collapsible section, and say when the
  answer stopped at a token limit.
- Rank alternatives by probability and show inline probability bars. Do not add
  a sortable alternatives table in v1.
- Do not add built-in demo presets, authentication, cloud API keys, or personal
  or corporate account identifiers or affiliations.

## Status

- [DONE] Verified same-origin API calls and Aspire dev proxy wiring.
- [DONE] Matched frontend request and response DTOs to
  `AgainstAllTokens.Api\Program.cs`.
- [DONE] Verified optional system prompt, required prompt, requested control
  ranges/defaults, loading state, inline ProblemDetails, and health indicator.
- [DONE] Verified ordered whitespace-preserving token output, confidence
  thresholds, visible whitespace markers, and modular ranked inspector.
- [DONE] Confirmed v1 excludes demo presets, sortable tables, authentication,
  cloud API keys, emails, and hard-coded credentials.
- [DONE] `npm run build` passed.
- [DONE] `npm test -- --watch=false` passed: 12 tests.
