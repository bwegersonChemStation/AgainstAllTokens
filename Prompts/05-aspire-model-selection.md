# 05 — Model Selection in Aspire

## Purpose

Start llama-server from Aspire along with the API and the Angular app, and let the
user choose the model. Keep the feature independent of any one computer: paths and
devices come from settings, never from source.

## Behavior

- **A model is named in the settings:** llama-server starts with it automatically.
- **No model is named:** llama-server is listed in the Aspire dashboard but not
  started. The user runs its "Choose model" command, picks from a list, and then
  starts it by hand. Choosing never starts, stops, or restarts anything.
- **Switching:** choose another model, then restart llama-server. The API and the
  Angular app keep running.
- **Your own server:** if `LlamaServer:BaseUrl` is set, Aspire does not add
  llama-server. A separately started server is used only in this case.
- The choice is not remembered after the AppHost stops.

## Settings

All are optional. As environment variables, replace `:` with `__`.

| Setting | Purpose | Default |
| --- | --- | --- |
| `LlamaServer:ModelPath` | Model to start automatically | None |
| `LlamaServer:ModelsDirectory` | Folder to list, with its subfolders | `Models` in the home folder |
| `LlamaServer:ServerExe` | llama-server for the graphics card | `llama-server` on `PATH` |
| `LlamaServer:NpuServerExe` | OpenVINO build of llama-server | None, so the NPU is not offered |
| `LlamaServer:Device` | `gpu` or `npu`, for automatic start | `gpu` |
| `LlamaServer:BaseUrl` | Address of a server the user starts | None |

- Blank values count as not set. Relative paths start at the repository root.
- Stop startup with an explanation when `BaseUrl` and `ModelPath` are both set, when
  the device is unknown, or when `npu` is requested without `NpuServerExe`.
- Name any ignored settings in the AppHost's output.

## Starting llama-server

- Run the executable directly, on a free port of `127.0.0.1` chosen when the AppHost
  starts. Give the API that address. A fixed port could belong to another server.
- Do not use Aspire's proxy for the endpoint. Before llama-server runs, the proxy
  accepts requests and leaves them waiting.
- Use `/health` as the health check. The API and the Angular app must not wait for it.
- Graphics card: `-ngl 99 -c 8192`, and `LLAMA_ARG_DEVICE` from the terminal if set.
- NPU: `-ngl 99 -c 1024`, `GGML_OPENVINO_DEVICE=NPU`, and
  `GGML_OPENVINO_NPU_CONFIG=NPU_COMPILER_TYPE=PLUGIN`.
- Remove every other inherited `LLAMA_ARG_*` and those two OpenVINO variables. Blanking
  them is not enough, because llama-server also reads blank values. An OpenVINO build
  does not even start when `LLAMA_ARG_DEVICE` names a graphics device.
- Pass `--cors-origins localhost`, so that websites cannot call the server. Refuse to
  start a build without that option, and say to update it.
- Before each start, check that the model and the executable exist. Explain failures on
  the llama-server resource only, and keep the picker usable afterward.

## Model list

- List `.gguf` files by path relative to the models folder, sorted, with sizes. Read
  the folder each time the dialog opens, and show which folder it is.
- Leave out `mmproj*` files, links, and folders that cannot be read. List a model split
  into parts once, with its total size, and only when every part is present.
- Accept a choice only if it matches a new listing.
- Reject a choice while llama-server is starting or stopping.
- The list cannot tell which models can chat or return log probabilities. The API
  reports missing log probabilities.

Keep settings, the model list, and launch arguments free of Aspire types, because the
[picker may later move](#possible-later-move-into-the-angular-page).

## Start script

`scripts\start-app.ps1` starts the AppHost and opens the dashboard's login link once.

- Read the link from `aspire ps --format Json`. Do not read it from the output of
  `dotnet run`, which leaves the link out when it is redirected.
- Leave the AppHost's output and Ctrl+C untouched. Ignore an AppHost that was already
  running, because its link is about to stop working.
- Find the graphics card and the OpenVINO build on each computer. Keep values that are
  already set, and start without the NPU if no build is found.
- Put the terminal's variables back afterward, removing those that were not set.

## Acceptance criteria

- Each behavior above works from the real dashboard, with real models on at least one
  computer. Name the computer that was tested.
- After a switch, the app's next answer names the new model. Choosing alone leaves the
  running model in place.
- A missing model, a missing executable, and a crash while loading each leave the picker
  working.
- No prompt reaches a server that Aspire did not start, unless `BaseUrl` is set.
- Stopping the AppHost stops the llama-server it started, and no other.
- Automated tests cover settings, the model list, arguments, and switching, using a
  stand-in for llama-server.

## Design decisions

| Decision | Reason |
| --- | --- |
| The picker is in the Aspire dashboard | The request was for an Aspire picker. It may move into the Angular page later |
| Choosing a model does not start it | The user decides when the running model is replaced |
| The choice is kept in memory only | The user chose not to have it remembered |
| The NPU is offered only when its build is configured | It needs a separate OpenVINO build of llama-server |
| A server started with the script needs `BaseUrl`, even on port 8080 | The API cannot tell whose server answers on a shared port, so a prompt could reach the wrong one |
| Only servers on this computer are accepted | Prompts must not leave the computer by mistake |
| A build without `--cors-origins` does not start | Otherwise websites could call the server unnoticed |
| The executable runs directly, not through PowerShell | No extra process sits between Aspire and the server when it stops |
| Each launch reads one unchangeable record of the choice | A launch cannot mix the model of one choice with the device of another |
| The executable is changed on the same resource between restarts | This gives one dashboard entry for both devices. If a later Aspire version stops allowing it, use one entry per device |

## Known risks

- **Port taken at the last moment:** another program could take the chosen port before
  llama-server starts. Restarting the AppHost picks a new one.
- **Slow status in the app:** the page checks health every 15 seconds and shows
  "Unavailable" while a model loads. The dashboard shows progress sooner. Showing the
  loading state in the page was left for later.
- **Switching during a generation:** the request fails with the API's existing error.
- **Stale results:** after a switch, the page keeps the previous answer, labeled with the
  previous model's name.
- **Abrupt end of the AppHost:** a llama-server may keep running. The README says how to
  find and stop it.

## Possible later move into the Angular page

This is not built or decided. To keep it cheap, the model list has no Aspire types,
models are identified by paths relative to the models folder, and the API knows only the
server's address.

The move would need:

- **API:** endpoints to list models, switch models, and report the current model and
  whether it is loading. Accept only names from the list, and stop other websites from
  triggering a switch.
- **Angular:** a model list, a loading state, and a rule for switching during a
  generation.
- **Aspire:** remove the "Choose model" command, or keep both pickers in agreement.
- **Process control**, in one of two ways:
  - llama-server's [router mode](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md#using-multiple-models)
    loads and unloads models on request. This looks like the better fit, but is untested
    here. Check that it returns log probabilities and frees graphics memory on a switch.
    The graphics card and the NPU would need separate routers.
  - The API asks the AppHost to restart the server. This needs a new local control channel.

One component must own the current model, so that a switch and a generation cannot
overlap.

## Implementation

- `AgainstAllTokens.AppHost\LlamaServer.cs`: settings, model list, and launch rules.
- `AgainstAllTokens.AppHost\LlamaServerResource.cs`: the Aspire resource and command.
- `AgainstAllTokens.Api\LlamaServerAddress.cs`: address rules shared with the AppHost.
- `AgainstAllTokens.AppHost.Tests\` and `AgainstAllTokens.FakeLlamaServer\`: tests and
  the stand-in server.

Built with .NET 10 and Aspire 17.0.2, whose command inputs are a preview feature.

## Status

- [DONE] Implemented as described, with API and AppHost tests.
- [DONE] On the laptop (RTX 5080 and Intel NPU), the AppHost switched from the
  graphics card to the NPU and back with real models, driven by the Aspire CLI. Each
  model returned token probabilities. Automatic start, a wrong model path, a separate
  server on port 8080, and shutdown were also checked there.
- [NOT TESTED] Stopping the AppHost from Visual Studio.
- [NOT TESTED] The RTX 4080 workstation.
