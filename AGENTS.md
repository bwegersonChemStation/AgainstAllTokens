# Agent instructions

This repository contains a localhost application for reviewing log probabilities
from a local llama.cpp server. See [README.md](README.md) for the current
architecture and setup. Do not assume future providers or features have been
chosen.

## Working with the user

- Grill the user on proposed changes: ask focused questions about goals,
  assumptions, tradeoffs, and acceptance criteria before making changes.
  Wait for answers when they affect the direction of the work.
- Explain relevant options and implications without presenting undecided choices
  as established requirements.
- Keep changes focused, and update relevant documentation as decisions are made.

## Portable and safe development

- Keep instructions reproducible across computers; avoid machine-specific paths
  and undocumented local setup.
- Do not commit credentials, private prompts, or sensitive model outputs. Use
  placeholders for examples.
- Check whether a model or provider exposes the required token log probabilities
  rather than assuming all LLMs do.
- When implementation exists, run the relevant existing checks and report what
  was tested and any limitations. Do not invent setup or test commands.

Reusable planning prompts live in [Prompts](Prompts/).
