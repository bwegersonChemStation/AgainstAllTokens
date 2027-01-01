# AgainstAllTokens — Agent Handoff Overview

## What This Project Is
A localhost learning tool built with **.NET Aspire**, an **ASP.NET Core Minimal API**, and **Angular** that sends prompts to a local `llama.cpp` (`llama-server`) instance and visualizes per-token log probabilities (`logprobs`) and top-K alternatives.

## Current State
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
- Do not add built-in demo presets or a sortable alternatives table in v1.
- Do not include any personal or corporate account names or affiliations in code, comments, or docs.

## Prompt Sequence
1. `01-solution-architecture-and-aspire.md` — Solution layout & Aspire wiring
2. `02-backend-api-logprobs-proxy.md` — Minimal API proxy & `logprobs` normalization
3. `03-angular-token-visualizer-ui.md` — Angular controls, color-coding & inspector
4. `04-dual-gpu-llama-server-setup.md` — `llama.cpp` launch script & `README.md`
5. `05-aspire-model-selection.md` — Starting `llama-server` and choosing models in Aspire