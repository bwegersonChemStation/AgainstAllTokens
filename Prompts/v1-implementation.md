# AgainstAllTokens v1 implementation plan

This is the record of v1. Aspire now also starts llama-server; see
[05-aspire-model-selection.md](05-aspire-model-selection.md).

Build a localhost learning tool for inspecting per-token log probabilities from
a separately running `llama.cpp` `llama-server`.

- Use .NET Aspire to orchestrate an ASP.NET Core Minimal API and Angular
  frontend. Configure the API's `LlamaServer:BaseUrl` with a default of
  `http://127.0.0.1:8080`.
- Check API and server availability through `GET /api/health`.
- Send non-streaming chat completions with token log probabilities enabled
  through `POST /api/generate`; expose chosen and alternative token log
  probabilities and their linear probabilities.
- Provide generation controls, a health indicator, whitespace-preserving
  confidence-colored output, and a modular token inspector with ranked
  alternatives.
- Supply a parameterized Windows CUDA server launcher and document local
  setup and hardware considerations.

The server and model must support the requested chat-completions log probability
fields; compatibility should be verified against the installed version.
Built-in presets, sortable alternative tables, authentication, rate limiting,
and cloud API keys are outside v1.
