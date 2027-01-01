# 05 — Model Selection in Aspire

## Purpose

Start llama-server from Aspire along with the API and the Angular app, and let the
user choose the model. Keep the feature independent of any one computer: paths and
devices come from settings, never from source.

**Needs first:** the AppHost from `01-solution-architecture-and-aspire.md`, and the API
with its address rules from `02-backend-api-logprobs-proxy.md`.
**Produces:** the `llama-server` resource with its "Choose model" command,
`scripts/start-app.ps1`, `AgainstAllTokens.AppHost.Tests`, and
`AgainstAllTokens.FakeLlamaServer`.

## Behavior

- **A model is named in the settings:** llama-server starts with it automatically.
- **No model is named:** llama-server is listed in the Aspire dashboard but not
  started. The user runs its "Choose model" command, picks from a list, and then
  starts it by hand. Choosing never starts, stops, or restarts anything.
- **The dialog** asks for a model and, if the NPU is offered, a device: the graphics card,
  which is the default, or the NPU. Afterward, the user sees which model was chosen and is told to press Start
  or Restart. In Aspire 17, the dashboard does not show the message of a command that
  succeeds, so return the text as a result that is displayed at once.
- **Starting without a choice** fails with "Choose a model first".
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

- Blank values count as not set. Relative paths start at the repository root. An
  executable given without a folder is looked up on `PATH`.
- Apply the address rules from `02` to `BaseUrl`.
- Stop startup with an explanation when `BaseUrl` and `ModelPath` are both set, when
  the device is unknown, or when `npu` is requested without `NpuServerExe`.
- An unknown `Device` is an error even without `ModelPath`, but is not checked when
  `BaseUrl` is set.
- Tell the user which settings are ignored, both in the AppHost's output and in the
  dashboard, because the Aspire CLI may send that output only to a log file: with `BaseUrl`, all the others, and
  without `ModelPath`, `Device`.

## Starting llama-server

- Run the executable directly with `-m <model> --host 127.0.0.1 --port <port>` and the
  options below, on a free port chosen when the AppHost starts. Give the API that address. A fixed port could belong to another server.
- Do not use Aspire's proxy for the endpoint. Before llama-server runs, the proxy
  accepts requests and leaves them waiting.
- Use `/health` as the health check. The API and the Angular app must not wait for it.
- Graphics card: `-ngl 99 -c 8192`, and `LLAMA_ARG_DEVICE` from the terminal if set.
- NPU: `-ngl 99 -c 1024`, `GGML_OPENVINO_DEVICE=NPU`, and
  `GGML_OPENVINO_NPU_CONFIG=NPU_COMPILER_TYPE=PLUGIN`.
- Remove every other inherited `LLAMA_ARG_*` and those two OpenVINO variables from the
  AppHost's own environment, and name the removed ones in the server's log. Blanking
  them is not enough, because llama-server also reads blank values. An OpenVINO build
  does not even start when `LLAMA_ARG_DEVICE` names a graphics device.
- Pass `--cors-origins localhost`, so that websites cannot call the server. Refuse to
  start a build without that option, and say to update it.
- Before each start, check that the model and the executable exist, and that the build's
  `--help` lists `--cors-origins`. Give up on `--help` after 30 seconds. Explain failures on
  the llama-server resource only, name the setting to correct, and keep the picker usable
  afterward.
- The two devices can use different executables, so a switch must also change the program
  that the same resource runs.

## Model list

- List `.gguf` files by path relative to the models folder, sorted, with sizes. Read
  the folder each time the dialog opens, and show which folder it is. Write the home
  folder as `~`, because its name often identifies a person.
- Leave out `mmproj*` files, links, and folders that cannot be read. List a model split
  into parts once, with its total size, and only when every part is present. Parts are
  named like `name-00001-of-00003.gguf`, and llama-server is given the first one.
- Accept a choice only if it matches a new listing.
- Reject a choice while Aspire shows llama-server as starting or stopping. A server that
  runs but is still loading its model does not count.
- The list cannot tell which models can chat or return log probabilities. The API
  reports missing log probabilities.

Keep settings, the model list, and launch arguments free of Aspire types, because the
[picker may later move](#possible-later-move-into-the-angular-page).

## Start script

`scripts\start-app.ps1` starts the AppHost and opens the dashboard's login link once. It
works in Windows PowerShell 5.1 and in PowerShell 7.

| Option | Purpose | Default |
| --- | --- | --- |
| `-ModelPath` | Start this model automatically | None |
| `-Device` | `gpu` or `npu`, for that model | `gpu` |
| `-GpuDevice` | Graphics device, such as `Vulkan0` | Found automatically |
| `-OpenVinoDirectory` | Folder to search for an OpenVINO build | `llama-openvino` in the home folder |
| `-NoBrowser` | Do not open the dashboard | Off |

- Read the link from `aspire ps --format Json`. Do not read it from the output of
  `dotnet run`, which leaves the link out when it is redirected.
- Leave the AppHost's output and Ctrl+C untouched. Ignore an AppHost that was already
  running, because its link is about to stop working.
- Find the graphics card with `llama-server --list-devices`. If it lists several devices
  and exactly one is NVIDIA, use that one. If the choice is unclear, show a warning that
  lists them, and let llama-server decide.
- Use the newest `llama-server.exe` in the OpenVINO folder. Start without the NPU if there
  is none. Say which card was chosen and whether the NPU is offered.
- Keep values that are already set, except where an option replaces them. Look for neither
  device when `LlamaServer__BaseUrl` is set.
- If the Aspire CLI is missing, show a warning that the app may not start without it, and
  try without opening the browser.
- A relative `-ModelPath` starts at the current folder, as usual in a terminal. The setting
  of the same name starts at the repository root.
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

## Automated tests

Test settings, the model list, and launch arguments by themselves. Test switching by
running the real AppHost and API, without the page, against a stand-in for llama-server.

`AgainstAllTokens.FakeLlamaServer` is a small web program that accepts the same arguments:

- `--help` prints `--cors-origins`.
- `/health` and `/v1/chat/completions` answer as llama-server does. The answer's text
  reports which copy of the program is running, the context size, and the `LLAMA_ARG_*` and
  `GGML_OPENVINO_*` variables it received.
- A model whose name starts with `slow` is unhealthy for five seconds. One that starts with
  `crash` exits at once with code 1.

Cover these cases with it:

- Without a model, llama-server is not started, and the API answers with HTTP 503 at once.
  Starting it fails until a model is chosen.
- A choice outside the models folder is refused.
- After choosing and starting, the answer names the model and shows the graphics card's
  settings. Choosing a second model on the NPU changes nothing until a restart. Then the
  answer shows the second model and only the NPU's settings.
- Leftover `LLAMA_ARG_*` and `GGML_OPENVINO_*` variables do not reach the server.
- A named model starts automatically, and is unhealthy while it loads.
- After a missing model and a crash, another model can still be chosen and started.
- `start-app.ps1` with fakes for `aspire`, `dotnet`, and `llama-server`: device choice,
  values that are already set, and variables put back afterward. It is meant for Windows,
  so also run it there, or report that as not run.

Use folder and model names with spaces and accented letters.

## Notes from the original build

It used .NET 10 and Aspire 17.0.2, whose command inputs were a preview feature. Check
whether that has changed.

It shows the message after a choice as a command's success message, and names ignored
settings only in the AppHost's output. The trial rebuild found that users may see neither.

## Status

- [DONE] Implemented as described, with API and AppHost tests.
- [DONE] On the laptop (RTX 5080 and Intel NPU), the AppHost switched from the
  graphics card to the NPU and back with real models, driven by the Aspire CLI. Each
  model returned token probabilities. Automatic start, a wrong model path, a separate
  server on port 8080, and shutdown were also checked there.
- [NOT TESTED] Stopping the AppHost from Visual Studio.
- [NOT TESTED] The RTX 4080 workstation.
