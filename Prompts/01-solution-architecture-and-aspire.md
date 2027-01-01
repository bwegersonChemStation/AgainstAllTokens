# 01 — Solution Architecture & .NET Aspire Orchestration

## Purpose

Keep the application a hardware-agnostic, localhost learning tool. Use .NET
Aspire to orchestrate an ASP.NET Core Minimal API and the Angular development
server, and by default a local `llama.cpp` server. The API proxies generation
requests to that server; the browser calls the API through the Angular same-origin
development proxy.

```text
Browser → Angular dev server → /api/** proxy → API → llama-server
          (frontend)                           (api)  (llama-server, or your own)
```

**Needs first:** the versions chosen in `00-handoff-overview.md`.
**Produces:** a solution that builds, and an AppHost that starts an API and a page that
have no features yet. `05-aspire-model-selection.md` adds `llama-server` later.

## Platform

- Every .NET project targets the same .NET version.
- The AppHost uses Aspire's hosting packages for .NET projects and JavaScript apps. Its
  tests use Aspire's testing package. In Aspire 17, those are `Aspire.Hosting.AppHost`,
  `Aspire.Hosting.DotNet` with `AddDotnetProject`, and `Aspire.Hosting.JavaScript`. The
  older `Aspire.AppHost.Sdk` and `AddProject<T>` are obsolete and cause build warnings.
- The Aspire CLI and its local development certificate are required. Aspire 17 needs parts
  of the CLI to build and run the AppHost, and otherwise tries to download them.
- Packages come from nuget.org only, as set in `NuGet.Config`.
- The AppHost references `YamlDotNet` directly only to replace a version with a known
  vulnerability that Aspire 17.0.2 brings. Leave it out if a restore gives no warning
  without it.

## What to build

### Solution

- Put every .NET project in `AgainstAllTokens.sln`. The Angular app is an Aspire resource,
  not a project in the solution.
- Ignore build output and models in git, as listed in `00`.

### Service defaults

- A shared library that the API uses, with one call to add services and one to map
  endpoints.
- OpenTelemetry metrics and traces for ASP.NET Core and outgoing HTTP requests, and .NET
  runtime metrics. Export them only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, which
  Aspire does.
- The API's own `/health` and `/alive`. These are separate from `/api/health`, which also
  checks `llama-server`.
- Never add prompts or answers to logs or telemetry.

### AppHost

- Add the API as `api`. Its launch profile lets the system choose a free port, so that it
  cannot clash with another program. If ASP.NET Core refuses port 0 on `localhost`, use
  `127.0.0.1`.
- Add the Angular app as `frontend`, run with its `start` script. Aspire chooses its port.
  The README tells the user to install the page's packages once. If Aspire also installs
  them by itself, that is fine.
- Give the page the API's HTTP endpoint as the environment variable `API_HTTP`.
- The page waits for the API. Neither waits for `llama-server`, which may not start until
  the user chooses a model.
- Give the API the address of `llama-server` as `LlamaServer__BaseUrl`. Until `05` is done,
  pass on `LlamaServer:BaseUrl` if it is set, and otherwise nothing.
- Make the AppHost easy for the Aspire CLI to find. The original used an
  `aspire.config.json` that names the AppHost project.

### Development proxy

- The Angular development server forwards `/api/**` to `API_HTTP`. The browser therefore
  calls `/api/...` on the page's own address, and no CORS setup is required.
- If `API_HTTP` is missing, show a message that says to run the page through Aspire, and end
  the process. In Angular 22, an error thrown in the proxy file shows the message but leaves
  the command running.

## Configuration

- Use normal .NET configuration. Do not hard-code settings for a GPU, computer, or model.
- The AppHost gives the API the address of the server it starts, or the one the user set.
  Run on its own, the API falls back to `http://127.0.0.1:8080`.
- No `appsettings.json` is needed.
- Keep the app localhost-only. Do not add authentication, cloud API keys, or
  user/corporate account identifiers or affiliations to source, comments, or
  documentation.

## Acceptance criteria

- The solution builds without warnings.
- Starting the AppHost shows `api` and `frontend` as running in the dashboard, and the
  page opens from its link there.
- A request to `/api/...` on the page's address reaches the API.
- `LlamaServer:BaseUrl` can be set per computer without changing source.
- Source and documentation contain no personal or corporate account identifiers, emails,
  affiliations, or credentials.

## Status

- [DONE] Verified solution and project paths, including the Angular folder.
- [DONE] Verified AppHost API/frontend resources and same-origin `/api/**`
  proxy wiring.
- [DONE] Verified Aspire propagation of `LlamaServer:BaseUrl`; no `appsettings.json` is required.
- [DONE] Targeted source/documentation scan found no emails or hard-coded
  credential assignments.
- [DONE] `dotnet build .\AgainstAllTokens.AppHost\AgainstAllTokens.AppHost.csproj --no-restore`
  succeeded with 0 warnings and 0 errors.
