# AgainstAllTokens — Agent Handoff Overview

## What This Project Is
A localhost learning tool built with **.NET Aspire**, an **ASP.NET Core Minimal API**, and **Angular** that sends prompts to a local `llama.cpp` (`llama-server`) instance and visualizes per-token log probabilities (`logprobs`) and top-K alternatives.

## Current State
- **Scaffolding:** Complete (`.AppHost`, `.ServiceDefaults`, `.Api`, Angular UI).
- **Verified Working:** The AppHost starts the API and the Angular UI, and the UI
  reaches the API through its development proxy. API and UI tests pass.
- **Not Yet Verified:** A real llama-server, model, and GPU on either machine.

## Machine Profiles
- **Workstation:** Windows, NVIDIA RTX 4080 (16 GB VRAM), no NPU.
- **Laptop:** Windows, NVIDIA RTX 5080 + NPU.
- **Shared Config:** `LlamaServer:BaseUrl` defaults to `http://127.0.0.1:8080`. Launch `llama-server.exe` via `scripts/start-llama-server.ps1`.

## Rules for Agents
- Keep all code hardware-agnostic and localhost-only (no auth, no cloud API keys).
- Do not add built-in demo presets or a sortable alternatives table in v1.
- Do not include any personal or corporate account names or affiliations in code, comments, or docs.

## Prompt Sequence
1. `01-solution-architecture-and-aspire.md` — Solution layout & Aspire wiring
2. `02-backend-api-logprobs-proxy.md` — Minimal API proxy & `logprobs` normalization
3. `03-angular-token-visualizer-ui.md` — Angular controls, color-coding & inspector
4. `04-dual-gpu-llama-server-setup.md` — `llama.cpp` launch script & `README.md`