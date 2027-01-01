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

## Prompt files

- The "0X files" are the numbered files in [Prompts](Prompts/), starting with
  [00-handoff-overview.md](Prompts/00-handoff-overview.md). Their goal is to rebuild the
  app from scratch on another computer, and to record its architecture for later work.
- Write a plan for every new feature, and have it reviewed by a separate Claude session
  before implementation. Use
  [Adversarial.Plan.Review.md](Prompts/Adversarial.Plan.Review.md).
- Update the 0X files with every new feature, including its design decisions and their
  reasons. Extend an existing file unless the feature is a separate part of the app.
- Put plans, filled-in review prompts, and review reports in `Prompt.Temp/`, next to
  `Prompts/`. Git ignores it, so nothing there reaches another computer. Only the user
  decides when to clean it up.
- Keep reusable prompts in `Prompts/`:
  [Adversarial.Review.md](Prompts/Adversarial.Review.md) reviews the code, and
  `Adversarial.Plan.Review.md` reviews a plan.
