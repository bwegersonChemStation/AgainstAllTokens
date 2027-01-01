# 01 — Solution Architecture & .NET Aspire Orchestration

## Purpose

Keep the application a hardware-agnostic, localhost learning tool. Use .NET
Aspire to orchestrate an ASP.NET Core Minimal API and the Angular development
server, and by default a local `llama.cpp` server. The API proxies generation
requests to that server; the browser calls the API through the Angular same-origin
development proxy.

## Platform and versions

- .NET 10: every project targets `net10.0`. Use the .NET 10 SDK, or a later one that can
  target it, with the .NET 10 runtime.
- Aspire 17.0.2: `Aspire.Hosting.AppHost`, `Aspire.Hosting.DotNet`, and
  `Aspire.Hosting.JavaScript` in the AppHost, and `Aspire.Hosting.Testing` in its tests.
  The Aspire CLI and its local development certificate are also needed.
- xUnit 2.9 for the .NET tests.
- Angular 22 for the frontend; see `03-angular-token-visualizer-ui.md`.
- Packages come from nuget.org only, as set in `NuGet.Config`.

These are the versions the app was built with. The project files and
`package-lock.json` are the source of truth for exact package versions.

## Verified repository layout

Paths below are relative to the repository root:

- Solution: `AgainstAllTokens.sln` (no `.slnx` file is present).
- Aspire AppHost project: `AgainstAllTokens.AppHost\AgainstAllTokens.AppHost.csproj`
  and `AgainstAllTokens.AppHost\Program.cs`.
- API project: `AgainstAllTokens.Api\AgainstAllTokens.Api.csproj` and
  `AgainstAllTokens.Api\Program.cs`.
- Shared Aspire service defaults: `AgainstAllTokens.ServiceDefaults\AgainstAllTokens.ServiceDefaults.csproj`
  and `AgainstAllTokens.ServiceDefaults\Extensions.cs`.
- API tests: `AgainstAllTokens.Api.Tests\AgainstAllTokens.Api.Tests.csproj`.
- AppHost tests: `AgainstAllTokens.AppHost.Tests\`, with a stand-in server in
  `AgainstAllTokens.FakeLlamaServer\`.
- Angular frontend: `against-all-tokens-ui\`, identified by
  `against-all-tokens-ui\angular.json` and `against-all-tokens-ui\package.json`.
- Angular development proxy: `against-all-tokens-ui\proxy.conf.cjs`.

- Launch scripts: `scripts\start-app.ps1` for the whole app and
  `scripts\start-llama-server.ps1` for a separate server.

The Angular frontend is an Aspire resource, not a project in the .NET solution.

## Orchestration and configuration

- `AgainstAllTokens.AppHost\Program.cs` registers the API project at
  `../AgainstAllTokens.Api/AgainstAllTokens.Api.csproj` and the Angular app at
  `../against-all-tokens-ui`. The frontend waits for the API, but neither waits for
  `llama-server`.
- Aspire supplies the API's HTTP endpoint to the Angular dev server as
  `API_HTTP`. The Angular proxy forwards `/api/**` to that endpoint. The browser
  therefore calls `/api/...` on the frontend origin; no browser CORS setup is
  required.
- The AppHost adds `llama-server` as a resource, as described in
  `05-aspire-model-selection.md`, and gives its address to the API as
  `LlamaServer__BaseUrl`. If `LlamaServer:BaseUrl` is set, the AppHost forwards
  that address and does not add `llama-server`. Run on its own, the API falls
  back to `http://127.0.0.1:8080`. Override it per machine through normal .NET
  configuration; do not hard-code GPU, machine, or model-specific settings.
- `AgainstAllTokens.ServiceDefaults` adds OpenTelemetry and the API's own `/health` and
  `/alive` checks. These are separate from `/api/health`, which also checks
  `llama-server`.
- There is no API `appsettings.json` currently. It is not needed for this
  configuration path: the AppHost supplies the default and override to the API
  at runtime.
- Keep the app localhost-only. Do not add authentication, cloud API keys, or
  user/corporate account identifiers or affiliations to source, comments, or
  documentation.

## Acceptance criteria

- The named project paths match the repository and the AppHost references the
  API and Angular frontend.
- Frontend `/api/*` requests are forwarded by its dev proxy to the Aspire API
  endpoint on the frontend's origin.
- The address of the server Aspire starts reaches the API. `LlamaServer:BaseUrl`
  replaces it and can be set without machine-specific
  source changes.
- The AppHost builds, and source/documentation contain no personal or corporate
  account identifiers, emails, affiliations, or hard-coded credentials.

## Status

- [DONE] Verified solution and project paths, including the Angular folder.
- [DONE] Verified AppHost API/frontend resources and same-origin `/api/**`
  proxy wiring.
- [DONE] Verified Aspire propagation of `LlamaServer:BaseUrl`; no `appsettings.json` is required.
- [DONE] Targeted source/documentation scan found no emails or hard-coded
  credential assignments.
- [DONE] `dotnet build .\AgainstAllTokens.AppHost\AgainstAllTokens.AppHost.csproj --no-restore`
  succeeded with 0 warnings and 0 errors.