# 03 — Angular Token Probability Visualizer UI

## Purpose

Build the localhost learning interface for generating text through the API and
inspecting each returned token's probability and alternatives. Keep API calls
same-origin and leave log-probability conversion to the backend.

**Needs first:** the solution from `01-solution-architecture-and-aspire.md`, and the API
contract in `02-backend-api-logprobs-proxy.md`.
**Produces:** the page in `against-all-tokens-ui`, and its tests.

The page must offer everything below. Its look, layout, and exact wording are free.

## Platform

- Angular with standalone components and signals, created with the Angular CLI. Use the
  CLI's default builder and test runner.
- npm, with a `start` script that runs the development server. Commit
  `package-lock.json`.
- Update what the page shows through signals, or another way that Angular notices. Recent
  versions do not notice plain fields that change after a network call.
- No component library is needed, and none was used.

## Calling the API

- Call `/api/health` and `/api/generate` with root-relative URLs. The development proxy
  from `01` forwards them. Do not hard-code API ports or add CORS configuration.
- `02` defines the request, the response, and the errors.

## Generation controls

| Control | Range | Default |
| --- | --- | --- |
| System prompt | Optional text | Empty |
| Prompt | Required text | Empty |
| Temperature | 0 to 2, in steps of 0.1 | 0.7 |
| Max tokens | 1 to 1024 | 128 |
| Top logprobs | 1 to 20 | 5 |

- Show the current value of each numeric control.
- **Generate** is disabled while the prompt is blank or a generation is running.
- Generation is not streamed. Starting one clears the previous answer, error, and selected
  token, and shows that the page is waiting for the model.
- If it fails, show the `detail` from the API next to the controls. Without one, show the
  HTTP status. Keep what the user typed, so that they can try again.

## Server status

- Show whether `llama-server` is being checked, connected, or unavailable.
- Check `/api/health` when the page opens, every 15 seconds, and after each generation.
  Stop checking when the page closes.

## Token output

- Show the name of the model that wrote the answer.
- Show the tokens in order, as one continuous text with its spaces and line breaks. Copying
  it must give the original text, without any markers.
- Color each token by probability, and show a legend:

  | Level | Probability | Color |
  | --- | --- | --- |
  | High | 0.70 or more | Green |
  | Medium | 0.30 up to 0.70 | Amber |
  | Low | Below 0.30 | Red |

- Every token must be visible and selectable, including ones that would have no width:
  - Spaces-only tokens are marked, for example with an underline.
  - Line breaks show `↵` where they occur, and still break the line. `\r\n` counts as one.
  - Empty tokens show `∅`.
  - Tokens that hold only part of a character show their bytes in hexadecimal, such as
    `F0 9F`.
- Put reasoning tokens in a separate section that can be collapsed, with their count. Open
  it at the start only if there is no answer after it.
- Say when the answer stopped at a token limit (`finishReason` is `length`), and when no
  token probabilities were returned.

## Selecting a token

- Hovering over a token, or moving the keyboard focus to it, shows it in the inspector. It
  stays there until another token is shown.
- Clicking a token, or pressing Enter or Space on it, pins it. While a token is pinned,
  hovering over others or moving the focus does not change the inspector.
- Choosing the pinned token again unpins it. Choosing another token pins that one instead.
- Show which token is pinned, both in the text and in the inspector.
- Tokens are reachable with the keyboard, and have names for screen readers.

## Token inspector

For the selected token, show:

- Its text, with visible markers: `·` for a space, `↵` for a line break, and `⇥` for a tab.
  Use `∅` for an empty token, and bytes in hexadecimal for part of a character.
- Its raw bytes, if the API returned them, with a note that it is part of a character.
- Its probability as a percentage with up to two decimals, and the exact value in a
  tooltip. Show `<0.01%` for smaller values above zero, and `>99.99%` for larger values
  below 100%, so that rounding never claims 0% or 100%. An exact 0 shows `0%`.
- Its raw log probability.
- Its alternatives, from most to least probable, each with its text, percentage, and a bar
  as long as its probability. Sorting them must not change the response's own order. Say so
  when there are none.

With nothing selected, explain how to select a token.

Do not add a sortable alternatives table, demo presets, authentication, cloud API keys, or
personal or corporate account identifiers.

## Verification

Test with a stand-in for the API. Cover:

- Control defaults, and **Generate** being disabled for a blank prompt.
- The page updating by itself after the health check, a successful generation, and a
  failed one.
- The color thresholds, at 0.70 and 0.30 and just below each.
- Markers for spaces, line breaks, empty tokens, and partial characters, with the copied
  text unchanged.
- Percentage rounding at both ends.
- Alternatives ranked without changing the response.
- Pinning, hovering while pinned, and unpinning.
- Reasoning kept apart from the answer, and the token limit notice.

Then run the production build and the tests:

```powershell
npm run build
npm test -- --watch=false
```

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
