# AgainstAllTokens — Agent Handoff Overview

## What This Project Is
A localhost learning tool built with **.NET Aspire**, an **ASP.NET Core Minimal API**, and **Angular** that sends prompts to a local `llama.cpp` (`llama-server`) instance and visualizes per-token log probabilities (`logprobs`) and top-K alternatives.

These numbered files (`00` to `05`, and any added later) are the "0X files". They have two
jobs: to let an agent rebuild the app from scratch on another computer, and to record the
architecture for later work.

## Scope of v1
- Check that the API and `llama-server` are available.
- Send one prompt at a time, without streaming, and return the chosen and alternative
  tokens with their log probabilities and linear probabilities.
- Provide generation controls, a health indicator, output colored by confidence that
  keeps its whitespace, and a token inspector with ranked alternatives.
- Start `llama-server` from Aspire with a choice of model, or use one the user starts.
- Work only with a server and model that return `logprobs` and `top_logprobs` from chat
  completions. Check this on the installed version, because not all of them do.

**Out of scope for v1:** built-in demo presets, a sortable alternatives table,
authentication, rate limiting, and cloud API keys.

## What a Rebuild Must Match
A rebuild is the same app when it gives the user the same experience: they can do the same
things, in the same way, and get the same information and the same protections.

| Must match | Free to change |
| --- | --- |
| What the user can do on the page, in the Aspire dashboard, and with the scripts | The code inside each part |
| Settings, script options, and their defaults | The page's look, layout, and exact wording |
| The thresholds, limits, and error cases in these files | Libraries, other than Aspire, ASP.NET Core, and Angular |
| Prompts staying on this computer, and other websites being kept out | Test frameworks and how the tests are organized |

Use the names under [Shared Names](#shared-names), because the files, the README, and
agents working on different parts all rely on them.

## Before Building: Choose Versions
Use the newest stable versions, not the ones listed here. Do this before writing any code:

1. Look up the newest stable .NET SDK, Aspire, Angular, and Node.js, and the newest
   stable versions of the other packages. Use the official release pages or package
   feeds, not memory. Leave out previews and release candidates.
2. Check that they support each other: the .NET versions that Aspire supports, and the
   Node.js and TypeScript versions that Angular supports. Using an older TypeScript or
   Node.js because Angular does not support the newest one yet is normal, not a conflict.
   For Node.js, take the newest long-term support version that Angular supports.
3. Prove it with an empty solution: an AppHost that starts an empty API and an empty
   Angular app, and one passing test in each test project. Include an Aspire command that
   asks for a choice from a list, because `05` depends on it and it was a preview
   feature. Discard the trial command afterward.
4. **If they work together:** use them, and replace the table below with the versions you
   used and the date.
5. **If the newest .NET, Aspire, and Angular do not work together:** stop and report to the user. Say which versions conflict, with the
   error or the documentation, and recommend the newest combination that does work. Wait
   for the user's choice. Do not quietly use older versions.

If a version can't be installed on the computer, for example because the SDK is missing,
report that in the same way. If a restore warns about a known vulnerability in a package
that another one brings in, reference a fixed version directly and record why. APIs named in these files may have changed in newer versions.
Keep the behavior, and use the current API.

**Last versions known to work together (January 2027).** The trial rebuilt the app from
these files on Linux, with a stand-in for `llama-server`.

| Part | Trial rebuild | Original build |
| --- | --- | --- |
| .NET | 11 (`net11.0`), SDK 11.0.101 | 10 (`net10.0`) |
| Aspire and its CLI | 17.0.2 | 17.0.2 |
| Angular | 22.3, with TypeScript 6.0 and RxJS 7.8 | The same |
| Node.js | 26.15.1 | Any that Angular CLI 22.3 accepts: `^22.22.3`, `^24.15.0`, or `>=26.0.0` |
| Tests | xUnit.net v3 4.0, Vitest 5, jsdom 31 | xUnit 2.9, Vitest 5, jsdom 31 |
| `YamlDotNet` | 18.1.2, because Aspire 17.0.2 brings 18.1.0, which has a known vulnerability (GHSA-r5w3-c3gf-w53h) | 18.1.2 |

## Build Order
Each file from `01` to `05` is one task that one agent can own. It says what it needs
first, what to build, and how to check it. The order differs from the numbers.

| Step | File | Needs | Produces |
| --- | --- | --- | --- |
| 1 | `01-solution-architecture-and-aspire.md` | The versions chosen above | The solution, service defaults, and an AppHost that starts an empty API and page |
| 2 | `02-backend-api-logprobs-proxy.md` | Step 1 | The API and its tests |
| 2 | `03-angular-token-visualizer-ui.md` | Step 1, and the API contract in `02` | The page and its tests |
| 3 | `05-aspire-model-selection.md` | Steps 1 and 2 | Starting `llama-server`, the model picker, the start script, and tests |
| 4 | `04-dual-gpu-llama-server-setup.md` | Step 3 | The script for a separate server, and the README |

`02` and `03` can be done at the same time. Their only contact is the API contract in
`02`, so neither may change it alone.

**Finished when:** every check in `01` to `05` passes, or is reported as not run, with the
reason. Real models, the graphics card, and the NPU can only be checked on a computer that
has them. Never report them as working because the tests pass.

## Shared Names

| Name | What it is |
| --- | --- |
| `AgainstAllTokens.sln` | The solution, in the `.sln` format even if `.slnx` is the default |
| `AgainstAllTokens.AppHost` | Aspire AppHost |
| `AgainstAllTokens.ServiceDefaults` | Health checks and OpenTelemetry |
| `AgainstAllTokens.Api` | The API |
| `against-all-tokens-ui` | The Angular app |
| `AgainstAllTokens.Api.Tests`, `AgainstAllTokens.AppHost.Tests` | .NET tests |
| `AgainstAllTokens.FakeLlamaServer` | Stand-in for `llama-server` in tests |
| `scripts/start-app.ps1`, `scripts/start-llama-server.ps1` | Launch scripts |
| `api`, `frontend`, `llama-server` | Resource names in the Aspire dashboard |
| `LlamaServer:*` | Settings, listed in `05` |

Other files at the repository root:

- `.gitignore`: build output, `node_modules`, `.angular`, `.vs`, `*.gguf`, and
  `/Prompt.Temp/`.
- `NuGet.Config`: nuget.org as the only package source.
- `global.json`: only if the chosen test framework needs it.
- `LICENSE`: MIT, copyright "AgainstAllTokens contributors".
- `README.md`: described in `04`.
- `AGENTS.md` and `Prompts/`: working rules and these files. Carry them over from the
  original repository. If `AGENTS.md` is missing, tell the user and continue.

## Current State
This section, and the Status section at the end of each file, describe the original build.
In a rebuild, nothing is done yet: treat every item as still to do.

- **Scaffolding:** Complete (`.AppHost`, `.ServiceDefaults`, `.Api`, Angular UI).
- **Verified Working:** The AppHost starts the API and the Angular UI, and the UI
  reaches the API through its development proxy. API and UI tests pass.
- **Verified on the Laptop:** Real models on the RTX 5080 and the NPU, including
  switching between them from the Aspire dashboard.
- **Not Yet Verified:** The workstation with the RTX 4080.

## Machine Profiles
- **Workstation:** Windows, NVIDIA RTX 4080 (16 GB VRAM), no NPU.
- **Laptop:** Windows, NVIDIA RTX 5080 + NPU.
- **Shared Config:** Aspire starts `llama-server.exe` on a port it picks. Settings are in prompt 05. To start the server yourself, use `scripts/start-llama-server.ps1` and set `LlamaServer:BaseUrl`.

## Rules for Agents
- Keep all code hardware-agnostic and localhost-only (no auth, no cloud API keys).
- Do not add anything listed as out of scope for v1.
- Do not include any personal or corporate account names or affiliations in code, comments, or docs.
- Do not put machine-specific paths in code or documentation.
