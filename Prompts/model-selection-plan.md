# Model selection in Aspire: implementation plan

**Plan revision:** 4 (approved 2027-01-01 and implemented; kept as a record).
`05-aspire-model-selection.md` describes the current behavior
**Review report:** `PromptTemp/model-selection-plan.review.md` (required before any implementation)

## Goal

Start llama-server from Aspire along with the API and the Angular app.

- **Model named in an environment variable:** that model starts automatically.
- **No model named:** the dashboard lists the available models. The user picks one,
  then starts llama-server by hand.

The prompts in `Prompts/` must also specify the feature. Restructuring them so that
they build a new application from scratch is later work and is out of scope here.

## Gate: before any implementation

1. Read `PromptTemp/model-selection-plan.review.md`. Git ignores that folder, so the
   report exists only on the computer where the review ran. If it is missing, or it reviews a
   different plan revision, stop and ask for the review.
2. Check each finding against the code and documentation. The report is advice, and
   it may be wrong.
3. Record each finding in [Review outcome](#review-outcome) as accepted or rejected,
   with a reason. Update the plan and raise its revision number. This update does not
   need a second review unless the design changes substantially.
4. Get the owner's approval of the updated plan. Only then change code, the README,
   or existing prompts.

## What the user will see

1. `dotnet run --project .\AgainstAllTokens.AppHost` starts the API and the Angular
   app. `llama-server` appears in the dashboard as not started.
2. **Choose model** on `llama-server` opens a dialog with a list of models, and a
   device list if an NPU build is configured.
3. **Start** runs the chosen model. Starting without a choice fails with
   "Choose a model first."
4. To switch, choose another model and press **Restart**. The API and the Angular app
   keep running. Choosing alone does not affect a running model.

## Settings

Environment variables, set before starting the AppHost. None are required.

| Variable | Purpose | Default |
| --- | --- | --- |
| `LlamaServer__ModelPath` | Model to start automatically | None, so the picker is used |
| `LlamaServer__ModelsDirectory` | Folder the picker lists | `Models` in the user's home folder |
| `LlamaServer__ServerExe` | llama-server for the graphics card | `llama-server.exe` on `PATH` |
| `LlamaServer__NpuServerExe` | OpenVINO build for the NPU | None, so the NPU is not offered |
| `LlamaServer__Device` | `gpu` or `npu`, for automatic start | `gpu` |
| `LlamaServer__BaseUrl` | Use a server that Aspire does not manage | None |

| Settings | Result |
| --- | --- |
| `BaseUrl` set | External server. Aspire does not add `llama-server`, and ignored settings are named in the log |
| `BaseUrl` and `ModelPath` both set | Startup stops with an explanation |
| `ModelPath` set | That model starts automatically |
| Neither set | Picker and manual start |

- Blank values count as not set. A relative path is relative to the repository root.
- An unknown device, or `npu` without `LlamaServer__NpuServerExe`, stops startup with an
  explanation.
- If the automatic model's file is missing, only `llama-server` fails. Choosing another
  model replaces the bad setting until the AppHost stops.
- **Changed behavior:** a server started with the script is used only when `BaseUrl` is
  set, even on port 8080. See decision 8.

## Design

### AppHost

- Add `llama-server` with `AddExecutable`, running the executable directly. Running it
  through PowerShell would put an extra process between Aspire and the server.
- Pick a free loopback port when the AppHost starts. Use it for `llama-server` and pass it
  to the API as `http://127.0.0.1:<port>`. The app then cannot send prompts to another
  server that happens to be running on 8080.
- Do not use Aspire's proxy for this endpoint. Before the server started, the proxy
  accepted connections and never answered, so Generate could wait for the API's
  10-minute limit. Without the proxy, the connection is refused at once.
- Add a health check on `/health`. llama-server answers 503 there while a model loads.
- Call `WithExplicitStart` only when no model is named.
- Add a `choose-model` command whose `Arguments` are `Choice` inputs. Fill the model
  list through `DynamicLoading`, so new files appear without restarting the app.
- Build arguments and environment variables in callbacks that read the current choice,
  held as one unchangeable record. Reject a new choice while the server is starting or
  stopping, so that one launch never mixes two choices.
- Do not make the API or Angular wait for `llama-server`. They must start without it.
- Keep the choice in memory. It is forgotten when the AppHost stops.

| Setting | Graphics card | NPU |
| --- | --- | --- |
| Context size | 8192 | 1024 |
| GPU layers | 99 | 99, as in the tested command |
| `GGML_OPENVINO_DEVICE` | Not set | `NPU` |
| `GGML_OPENVINO_NPU_CONFIG` | Not set | `NPU_COMPILER_TYPE=PLUGIN` |
| `LLAMA_ARG_DEVICE` | Passed on from the terminal | Not set, because it names a graphics device |

Before creating the AppHost builder, remove every `LLAMA_ARG_*` variable and both OpenVINO
variables from the AppHost's own process, and log the names removed. Then set only what
the table lists. Variables must be absent and not blank, because llama-server also reads
blank ones. This applies only when Aspire manages the server.

Pass `-m`, `--host 127.0.0.1`, `--port`, `-ngl`, `-c`, and `--cors-origins localhost`. The
last one makes llama-server reject requests from other websites. A build that does not
support it will not start, and the message must say to update it. See decision 10.

### Model list

- List `.gguf` files in the folder and its subfolders by relative path, sorted, with
  sizes. Skip links and folders that cannot be read.
- Leave out `mmproj*` files. For a model split across files, list it once, with its total
  size, and only if every part is present.
- Accept a submitted choice only if it matches an entry in a new listing. This also
  rejects made-up paths sent by other Aspire clients.
- Opening the dialog again refreshes the list.
- If the folder is missing or empty, say which folder was searched.
- Check again at start that the file exists.
- The list cannot tell whether a model is a chat model or returns log probabilities.
  The API already reports an error when they are missing.

### API address check

- Accept only `localhost`, `127.0.0.0/8`, and `::1` in `LlamaServer:BaseUrl`. Any other
  address stops startup with an explanation, like today's check for invalid addresses.
  The AppHost makes the same check, so the mistake is reported early.
- Reject addresses that contain a user name or password, without repeating the value.
- Do not follow redirects from llama-server, which could lead to another computer.
- Custom ports, `https`, and a trailing `/v1` keep working.

### Code layout

- `AgainstAllTokens.AppHost/LlamaServer.cs`: settings, model list, arguments. Plain C#
  with no Aspire types, so that it can move later.
- `AgainstAllTokens.AppHost/Program.cs`: wiring only.
- `AgainstAllTokens.AppHost.Tests/`: new test project, added to the solution.
- `scripts/start-llama-server.ps1`: unchanged, for running the server separately.
- `AgainstAllTokens.Api/Program.cs`: the address check below, with tests.
- The Angular app: unchanged.

## Evidence so far

Scratch projects on Aspire 17.0.2 were run on Linux with a fake server. They were
not run on Windows, or with a real llama-server, graphics card, or NPU.

| Checked | Result |
| --- | --- |
| Explicit start | The resource stayed at `NotStarted` until started |
| Automatic start when a model is named | Started and became healthy |
| `Choice` inputs on a resource command | The dashboard showed both lists |
| File added while the app was running | Appeared in the list |
| New arguments and environment after a restart | Applied |
| Different executable after a restart | Applied, by changing `ExecutableAnnotation.Command` |
| Start without a model | Failed with "Choose a model first." |
| Environment variable set in the terminal | Inherited by the server, and could be cleared |

After the review, a second scratch project repeated this through the real dashboard:

| Checked | Result |
| --- | --- |
| Graphics card, NPU, and graphics card again, using the dialog and Start or Restart | Right program, model, and settings each time, in a new process |
| Model path with spaces and accented letters | Passed correctly |
| API given the server's address before the server started | The API started without waiting |
| Same port after each restart | Yes |
| Inherited `LLAMA_ARG_*` variables removed from the AppHost process | Absent from the server |
| Processes left after Ctrl+C | None |

Aspire's documentation describes the interaction service as a preview, so it may change
in a later version.

## Prompt and documentation changes

| File | Change |
| --- | --- |
| `Prompts/05-aspire-model-selection.md` | New. Specifies the behavior, settings, edge cases, and acceptance criteria |
| `Prompts/00-handoff-overview.md` | Add 05 to the sequence. Update the shared configuration, which points everyone to the script. Correct "Not Yet Verified", since the README records real runs |
| `Prompts/01-solution-architecture-and-aspire.md` | Describe `llama-server` as an optional Aspire resource, with the new settings |
| `Prompts/02-backend-api-logprobs-proxy.md` | Add the address check |
| `Prompts/04-dual-gpu-llama-server-setup.md` | Describe the script as the separate-server route. Correct the CUDA-only wording |
| `Prompts/v1-implementation.md` | Add a pointer to 05. Otherwise keep it as the v1 record |
| `Prompts/initial-discovery.txt` | Point to 05 as well as the v1 plan |
| `Prompts/Adversarial.Review.md` | Add checks for the new resource. Remove the user-secrets check, which the README contradicts. Separate portability review from proof that a computer was tested |
| `README.md` | Make the Aspire route the quick start, keeping the npm install step. Keep the script as an alternative that needs `BaseUrl`. Explain chosen versus running model, and the NPU's 1024-token limit for prompt and answer together |

`03` does not change, because the Angular app does not. Prompt 05
will state required behavior rather than copy the code, and will avoid instructions that
suit only one machine or coding agent. That keeps it useful for a from-scratch build.

## Steps

1. Complete the gate above.
2. **Windows trial first.** On the laptop, use a scratch project and the two real
   llama-server builds to switch from graphics card to NPU and back. Record both build
   versions, and check that both accept `--cors-origins`. If switching programs fails, use
   two dashboard entries, one per device (decision 11).
3. Add the settings, model list, and arguments, with unit tests.
4. Add the API address check, with tests.
5. Wire the resource and command into the AppHost, with fake-server tests for a slow
   load, a crash while loading, and a start without a choice.
6. Run the full test suite, then the acceptance checks on Windows.
7. Update the prompts and README to match what was verified.

## Acceptance checks

- With no settings, the API and Angular start, and `llama-server` waits.
- Choosing a model in the dashboard and pressing Start leads to "Connected" in the app,
  and a prompt returns token probabilities.
- Choosing a second model leaves the first one running. After Restart, a new prompt
  reports the second model.
- With another server on port 8080, or a second AppHost, no prompt reaches the wrong one.
- A request with another website's `Origin` is rejected.
- Prompt text does not appear in the server's log in the dashboard.
- `LlamaServer__ModelPath` starts that model without a prompt. A wrong path shows a
  clear failure, and the picker still works.
- A missing executable, an empty model folder, and an unsupported build each give a
  clear message, and the picker still works afterward.
- Ctrl+C and Visual Studio's Stop leave no llama-server process that Aspire started.
  Closing the terminal or ending the AppHost abruptly is also tried. If a process
  survives, the README says how to find and stop it.
- `LlamaServer__BaseUrl` still works with a separately started server on this computer.
  An address on another computer, or one with a password, stops startup.
- If an NPU build is configured, one small model runs on it from the dashboard. If not,
  the dialog does not offer the NPU.
- The README and prompts say which computer was tested, and that the RTX 4080
  workstation was not.

## Known risks

- **Port taken at the last moment:** another program could take the chosen port before
  llama-server starts. Restarting the AppHost picks a new one.
- **Slow status in the app:** the app checks health every 15 seconds and shows
  "Unavailable" while a model loads. The dashboard shows progress sooner.
- **Switching during a generation:** the request fails with the API's existing error.
- **Stale results:** the page keeps the previous model's output after a switch, labeled
  with the previous model's name.

## Possible later move into the app's page

The picker is built in Aspire now. The owner may later want it in the Angular page. None
of the work in this section is part of this plan, except the choices listed first.

**Choices now that keep the move easy**

- Keep the model list and its filtering rules free of Aspire types, with their own tests.
- Identify a model by its path relative to the models folder. Only the AppHost turns it
  into a full path, so a browser would never need to see or send one.
- Keep the API unaware of how the server was started. It only needs the base URL.

**Work the move would need**

| Area | Work |
| --- | --- |
| API | Endpoints to list models, switch models, and report the current model and whether it is loading |
| Angular | A model list, a loading state, and a rule for switching during a generation |
| Process control | A way for the API to switch models, which it does not have today. See below |
| Security | Accept only names from the list, never paths, and stop other websites from triggering a switch |
| Aspire | Remove the `choose-model` command, or keep both pickers in agreement |
| Prompts | Update 01, 02, 03, and 05 |

**Two ways to switch models from the page**

- **llama-server's
  [router mode](https://github.com/ggml-org/llama.cpp/blob/master/tools/server/README.md#using-multiple-models):**
  it lists a folder of models and loads or unloads them on request, so the API would call
  it over HTTP and name the model in each generation request. Aspire would start the
  router without a model. One router uses one llama.cpp build, so the graphics card and
  NPU would need separate routers.
- **The API asks the AppHost to restart the server:** this keeps one process per model,
  but needs a new local control channel between the API and the AppHost.

Router mode looks like the better fit, but it has not been tested with this app. Check
first that it returns log probabilities, and that it frees graphics memory on a switch.
One component must own the current model, so that a switch and a generation cannot
overlap.
It is not used now because the request is for an Aspire picker with a manual start.

## Decisions

Answered by the owner.

| # | Question | Decision |
| --- | --- | --- |
| 1 | Where does the picker go? | The Aspire dashboard for now. Plan for a possible later move into the app's page |
| 2 | Does choosing a model also start it? | No, start is a separate step |
| 3 | Is the NPU in this version? | Yes, shown only when its build is configured |
| 4 | Is the last choice remembered? | No |
| 5 | Does the app's page show that a model is loading? | Not now. Improve it later |
| 6 | Which computers must it be tested on? | The laptop only. The README and prompts must say that the RTX 4080 workstation is untested |
| 7 | What are the "other environments" for the later prompts? | Other machines and other coding agents |
| 8 | Is a server started with the script picked up automatically? | No. It needs `LlamaServer__BaseUrl`, even on port 8080 |
| 9 | Can the app use a model on another computer? | No, this computer only |
| 10 | What if a llama-server build cannot block other websites? | It does not start under Aspire, and the message says to update it |
| 11 | What if Windows cannot switch programs on Restart? | Two dashboard entries, one for the graphics card and one for the NPU |
| 12 | Who runs the Windows checks? | Claude, on the laptop. The owner tries the picker once at the end |

## Review outcome

Review of revision 2 by GPT-6 (Codex), 2027-01-01. Verdict: proceed with changes. It
challenged none of the seven decisions.

| Finding | Decision | Reason | Plan change |
| --- | --- | --- | --- |
| F1 | Accepted | The API uses whatever answers on 8080 and cannot tell whose server it is | Own port for the managed server, decision 8 |
| F2 | Partly accepted | The switch now works through the real dialog on Linux, but Windows is unproven | Windows trial first, single record, decision 11 |
| F3 | Mostly accepted | Older builds would ignore the variable silently. Current llama.cpp source does not support the claim that other localhost pages are allowed: `localhost` means same-origin only | Explicit argument, decision 10 |
| F4 | Accepted | The API accepts any HTTP address. The script only listens on this computer, so this is a product choice | API address check, decision 9 |
| F5 | Accepted | llama.cpp reads the environment before the arguments and stops on a bad value. The earlier plan to blank `LLAMA_ARG_DEVICE` was wrong for the same reason | Variables removed from the AppHost process |
| F6 | Mostly accepted | Different failures need separate checks. Measuring graphics memory through rapid restarts is more than this tool needs | Fake-server tests and shutdown checks |
| F7 | Mostly accepted | Matching a new listing already blocks made-up paths, so separate path checks and result limits are not needed | Model list rules |
| F8 | Mostly accepted | Incomplete models should not be listed. The page already has a message for an empty token list | All parts required |
| F9 | Accepted | The combinations were not defined | Settings table and rules |
| F10 | Accepted as documentation | Choosing and running are different states, and the NPU limit is real | README and acceptance checks |
| F11 | Partly accepted | Aspire's dashboard login stays on by default. One check that prompts stay out of the log is enough | Acceptance check |
| F12 | Accepted as a note | It concerns the later move only | One sentence in that section |
| F13 | Accepted | The named files would contradict prompt 05 | Prompt changes table |
