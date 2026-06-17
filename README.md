## "Vibe coded"

## My objectives 

- get models running locally
- explore more agentic engineering workflows
- build my own very simple "orchestration" workflow

### Result

- Used mattpocock's [handoff](https://github.com/mattpocock/skills/tree/main/skills/productivity/handoff) + [grill-me](https://github.com/mattpocock/skills/tree/main/skills/productivity/grill-me) to build a simple agent orchestrator workflow
- Experimented with opencode and a few different local models but landed on `Qwen3.6-27B`. It fit nicely on my Nvidia RTX 4090 while still having enough space for my to run tiny local whisper model for my local dictation setup.
config here :
```
"G:\AI\llama-cpp\llama-server.exe" ^
  -m "G:\AI\models\Qwen3.6-27B-Q4_K_M.gguf" ^
  --host 0.0.0.0 ^
  --alias qwen3.6-27b ^
  --port 8076 ^
  --ctx-size 65536 ^
  -ngl 999 ^
  --flash-attn on ^
  -ctk q8_0 ^
  -ctv q8_0 ^
  --jinja ^
  --temp 0.6 ^
  --top-p 0.95 ^
  --top-k 40 ^
  --repeat-penalty "1.0" ^
  --chat-template-file "G:\AI\models\qwen3.6\qwen3.6_chat_template.txt"
```

note: to get this model working correctly with opencode I had to install the chat template to prevent it from spewing errors - see here : [huggingface Qwen-Fixed-Chat-Templates](https://huggingface.co/froggeric/Qwen-Fixed-Chat-Templates)

## Orchestrator Workflow

For each stage:

1. **Orchestrator** spawns implementation sub-agent with stage spec from plan + handoff doc
2. **Implementation sub-agent** completes work, builds, returns to orchestrator
3. **Orchestrator** spawns code review sub-agent with handoff doc
4. **Code review sub-agent**:
   - Conducts code review
   - Writes summary to temp dir (`/tmp/opencode/review-stage-N.md`) ONLY if critical issues found
   - Returns: `{"requiresChanges": true/false, "filePathToCodeReviewSummary": "<path or null>"}`
5. **Orchestrator** reads result:
   - If `requiresChanges == true`: spawns "code review fix" sub-agent with the review summary file. Sub-agent fixes issues, verifies, returns.
   - If `requiresChanges == false`: skip fix step.
6. **Orchestrator** marks stage complete, commits, optionally asks user to start next stage. (I added this because I wanted to "review" if the orchestration flow itself was actually working correctly - not so much to review the code itself)

---
after a few days of experimentation and after getting the really simple orchestration system in place, letting me leave it running overnight without interruption.

Below is all AI generated - its a working library that actually does work for a side project i'm working on but I would not look at the code... :vomit
---
## What MHookGpuScreenCap Does

MHookGpuScreenCap is a Windows-focused .NET 9 library for capturing live desktop pixels through DXGI Desktop Duplication and feeding selected regions into a CRNN OCR pipeline. The core surface is intentionally small: frame providers return captured bitmap frames, OCR code turns line crops into text, and the test tooling validates the real playback-to-capture-to-OCR path against reviewed fixtures.

The library is useful when a project needs to observe text rendered by another desktop application or media playback surface without instrumenting that application directly. Its current implementation is practical rather than general-purpose: it assumes an unlocked interactive Windows desktop, a hardware GPU, configured OCR model assets, and stable capture regions. The repository also includes fixture-generation tools, reference crops, and desktop integration tests for validating timing-sensitive OCR behavior.

## ScreenCapHelper

[`screencaphelper`](screencaphelper/) is a separate .NET 9 WPF tray utility for selecting a screen region and copying monitor-local physical-pixel coordinates as compact JSON. It is designed as a small companion tool for choosing capture/OCR rectangles, with per-monitor DPI handling, global `Ctrl+Alt+P` activation, tray controls, clipboard retry handling, and its own isolated test suite.

<video src="screencaphelper/demo.mp4" controls></video>

# MHookGpuScreenCap Test Harness

This repository contains the production screen-capture/OCR library and a Windows integration harness for the real playback-to-OCR path:

```text
WPF MediaElement -> MagicOnion RPC -> DXGI desktop capture -> CrnnOcrEngine
```

The harness deliberately captures the live desktop. Run desktop tests only on an unlocked, interactive Windows session with the playback area unobstructed.

## Prerequisites

- Windows with an interactive, unlocked desktop.
- A hardware GPU and an available DXGI output.
- .NET 9 SDK. `global.json` pins the `9.0.3xx` feature band.
- `example-capture.mp4` present at the repository root.
- For OCR fixture tooling: a CRNN ONNX model and matching dictionary file.

HDR and SDR displays are supported. The native `1574x866` example video must fit completely on the first output of the first hardware adapter. The default playback position is physical pixel `(0, 0)`.

Do not interact with, cover, minimize, lock, or switch away from the configured playback region while desktop tests or fixture generation are running.

## Restore And Build

Run commands from the repository root:

```powershell
dotnet restore MHookGpuScreenCap.sln --configfile NuGet.Config
dotnet build MHookGpuScreenCap.sln --no-restore --configuration Debug
```

Warnings are treated as errors.

## Run Tests

```powershell
dotnet test MHookGpuScreenCap.sln --no-restore --no-build --configuration Debug
```

This includes:

- Fast harness unit tests.
- Serialized WPF playback-host contract tests.
- A real DXGI desktop-capture test.

Desktop tests fail rather than skip when their prerequisites are unavailable. They launch a borderless, topmost video window and capture part of the live desktop.

To restore, build, and test in one sequence:

```powershell
dotnet restore MHookGpuScreenCap.sln --configfile NuGet.Config
dotnet build MHookGpuScreenCap.sln --no-restore --configuration Debug
dotnet test MHookGpuScreenCap.sln --no-restore --no-build --configuration Debug
```

## Run Selected Tests

Fast tests only:

```powershell
dotnet test tests\MHookGpuScreenCap.Testing.UnitTests\MHookGpuScreenCap.Testing.UnitTests.csproj --no-restore --configuration Debug
```

Desktop integration tests:

```powershell
dotnet test tests\MHookGpuScreenCap.IntegrationTests\MHookGpuScreenCap.IntegrationTests.csproj --no-restore --configuration Debug
```

Playback-host contract tests only:

```powershell
dotnet test tests\MHookGpuScreenCap.IntegrationTests\MHookGpuScreenCap.IntegrationTests.csproj --no-restore --configuration Debug --filter "FullyQualifiedName~PlaybackHostContractTests"
```

DXGI capture test only:

```powershell
dotnet test tests\MHookGpuScreenCap.IntegrationTests\MHookGpuScreenCap.IntegrationTests.csproj --no-restore --configuration Debug --filter "FullyQualifiedName~DxgiCaptureTests"
```

## Local OCR Configuration

OCR fixture tooling needs machine-local asset paths. Create an ignored root `appsettings.json` from the committed example:

```powershell
Copy-Item appsettings.example.json appsettings.json
```

Set at least:

```json
{
  "Ocr": {
    "ModelPath": "C:\\path\\to\\rec.onnx",
    "DictPath": "C:\\path\\to\\dict.txt",
    "MaxThreads": 24
  },
  "Playback": {
    "Left": 0,
    "Top": 0
  },
  "Assets": {
    "VideoPath": "example-capture.mp4",
    "ManifestPath": "Fixtures/example-capture.expected.json"
  }
}
```

Machine-specific `appsettings.json` files must not be committed.

Settings are located in this order:

1. The path in `MHOOK_TEST_SETTINGS`.
2. `appsettings.json` beside the running test/tool assembly.
3. Repository-root `appsettings.json`.

To use an explicit location in PowerShell:

```powershell
$env:MHOOK_TEST_SETTINGS = 'C:\path\to\appsettings.json'
```

The fixture tool also supports `--settings <path>`, which is the clearest option for manual runs.

If the OCR provider's native TensorRT DLLs are stored in the repository `runtime-deps` directory, prepend that directory to `PATH` for the tool process:

```powershell
$env:PATH = (Resolve-Path .\runtime-deps).Path + ';' + $env:PATH
```

TensorRT may spend roughly a minute preparing the first inference for a new crop shape. Increase the ignored local `Timeouts.OcrMilliseconds` when authoring fixtures if the default timeout expires during this one-time preparation; keep committed defaults unchanged.

## Fixture Generation Spec

`validate` and `generate` consume a separate generation spec containing manually chosen timestamps and line rectangles. Rectangles use native video-relative physical pixels; each region represents one OCR text line.

The example authoring spec is `Fixtures\example-capture.generate.json`. It uses the real native `1574x866` video dimensions, an approximately 21-second duration, reviewed `320x50` line crops, and checkpoints for the stable visible text states plus a blank center crop.

When reviewing the video manually, record every visible character transition to the nearest `100 ms` or better:

```text
00:06.100  100 / 1999 -> 100 / 1
00:06.700  100 / 1    -> 100 / 12
```

These observations are used to place correctness checkpoints inside stable intervals and document editing transitions. A checkpoint should not accidentally land on a caret movement or partially typed value unless that transient state is itself an intentional test case.

`validate` and `generate` runs are seek-based: they seek to each specified timestamp and perform one OCR attempt per region. They do not OCR the whole video continuously. The observed DXGI capture loop runs at roughly `22-24 Hz` (`42-45 ms` per captured frame).

For exact transition discovery, the standalone `tools\MHookGpuScreenCap.FrameTransitions` console app can inspect every decoded frame using its real presentation timestamp:

```powershell
dotnet run --project tools\MHookGpuScreenCap.FrameTransitions -- `
  --input .\example-capture.mp4 `
  --crop 10,50,320,50 `
  --pixel-threshold 8 `
  --changed-ratio 0.0005 `
  --mean-difference 0.03 `
  --csv .\TestResults\FrameTransitions\counter.csv `
  --export-dir .\TestResults\FrameTransitions\counter
```

This is an authoring aid only. It identifies candidate transition timestamps and exports review PNGs, but approved references must still come from the real WPF -> DXGI path. Its crop coordinates are direct decoded-video pixels and can differ from the playback/DXGI fixture coordinates.

Direct decoding confirms a short `100 / 1234` state beginning near `9.900 s`. WPF `MediaElement` seeking does not render that state reliably: nearby seeks can produce `123` or `1235`. It is therefore not used as a seek-based checkpoint.

## Validate The Real Pipeline

`validate` checks settings and the generation spec, inspects desktop prerequisites, initializes OCR, launches the WPF host, loads the video, and seeks/captures/OCRs the first checkpoint. It does not create or modify an expected manifest.

```powershell
dotnet run --no-restore --project tests\MHookGpuScreenCap.TestTools -- `
  validate `
  --settings .\appsettings.json `
  --spec .\Fixtures\example-capture.generate.json `
  --output .\TestResults\DesktopIntegration\example-capture-validate
```

The specified validation output directory must be empty or absent.

## Generate A Full Draft Fixture

```powershell
dotnet run --no-restore --project tests\MHookGpuScreenCap.TestTools -- `
  generate `
  --settings .\appsettings.json `
  --spec .\Fixtures\example-capture.generate.json `
  --output .\TestResults\DesktopIntegration\example-capture-tightened-final
```

Full generation refuses to use a nonempty output directory. It never overwrites the approved fixture manifest.

Generated files include:

```text
TestResults/DesktopIntegration/example-capture-tightened-final/
  draft.expected.json
  tool.log
  <checkpoint>--<region>.png.diagnostic.json
  references/
    <checkpoint>--<region>.png
```

Reference crops are lossless PNGs captured through DXGI. Draft OCR text is proposed data for human review, not automatically approved truth.

When `--output` is omitted, the tool creates:

```text
TestResults/DesktopIntegration/<command>-<UTC timestamp>-<process id>/
```

## Regenerate Selected Checkpoints

Use repeatable `--checkpoint` arguments with the same draft output directory:

```powershell
dotnet run --no-restore --project tests\MHookGpuScreenCap.TestTools -- `
  generate `
  --settings .\appsettings.json `
  --spec .\Fixtures\example-capture.generate.json `
  --output .\TestResults\DesktopIntegration\example-capture-tightened-final `
  --checkpoint typed-12 `
  --checkpoint deleted-to-empty
```

Targeted generation replaces only the named entries in `draft.expected.json` and preserves unrelated draft checkpoints. It still refuses to write directly into the approved fixture directory.

Review the draft JSON, OCR text, PNG crops, and diagnostics manually before promoting any files into `Fixtures`. Fixture promotion is intentionally not automated.

## Approved Example Fixture

The approved fixture lives under:

```text
Fixtures/example-capture.expected.json
Fixtures/references/
```

The approval review verified all of the following against the visible video:

- Exact transition timestamps and stable intervals for every typed or deleted character.
- Checkpoint IDs, timestamps, and their state-specific timing tolerances.
- Native-pixel rectangles contain exactly one intended line and exclude unrelated UI where possible.
- Proposed expected text is manually corrected where OCR disagrees with the image.
- Every PNG reference is tightly cropped, stable, and free of transition-frame artifacts.
- Any per-region similarity override is justified by repeatable evidence rather than used to hide a bad crop.
- The blank checkpoint is an approved documented exception: its reference crop is visibly empty, while this OCR model repeatedly returns low-confidence `EP` with mean character confidence `0.498`. The approved expected text remains empty.

The current reviewed stable states are:

| Checkpoint | Timestamp | Tolerance | Visible expectation |
| --- | ---: | ---: | --- |
| `initial-200-over-1999` | `300 ms` | `+-100 ms` | `File Edit View`; `200 / 1999` |
| `value-100-over-1999` | `1,000 ms` | `+-30 ms` | `100 / 1999` |
| `typed-1` | `6,150 ms` | `+-30 ms` | `100 / 1` |
| `typed-12` | `6,900 ms` | `+-250 ms` | `100 / 12` |
| `typed-1231` | `8,500 ms` | `+-500 ms` | `100 / 1231` |
| `typed-1235` | `10,430 ms` | `+-100 ms` | `100 / 1235` |
| `typed-1236` | `12,000 ms` | `+-500 ms` | `100 / 1236` |
| `typed-ab` | `14,900 ms` | `+-50 ms` | `100 / AB` |
| `typed-abc` | `15,300 ms` | `+-200 ms` | `100 / ABC` |
| `deleted-to-10` | `16,800 ms` | `+-100 ms` | `10 / ABC` |
| `deleted-to-1` | `17,060 ms` | `+-30 ms` | `1 / ABC` |
| `deleted-to-empty` | `17,400 ms` | `+-200 ms` | `/ ABC` |
| `typed-nu` | `18,000 ms` | `+-300 ms` | `NU / ABC` |
| `typed-null` | `19,500 ms` | `+-500 ms` | `NULL / ABC` |
| `blank-center` | `12,000 ms` | `+-500 ms` | visually blank; OCR currently proposes `EP` |

The committed fixture manifest and PNG references are the source of truth for the example capture.

## Tool Exit Codes

| Code | Meaning |
| --- | --- |
| `0` | Success/help |
| `2` | Invalid command or options |
| `3` | Settings file or generation-spec file could not be located |
| `4` | Aggregated static validation failure, including missing video/OCR assets |
| `5` | Unsafe output collision or other I/O failure |
| `6` | Host, RPC, DXGI, OCR, or other runtime failure |
| `130` | User cancellation (`Ctrl+C`) |

## Logs And Diagnostics

- Tool artifacts: the selected `--output` directory.
- Active WPF host log: `logoutput\log-latest.txt` under the relevant built test/tool output directory.
- On a host-related fixture-tool failure, the active host log is copied into the tool output when possible.
- Host stdout/stderr are diagnostics only; RPC control uses loopback MagicOnion.
- OCR logs use asset filenames and hashes. Full OCR asset paths are only reported for relevant file-access failures.

## Troubleshooting

### `E_ACCESSDENIED` from `DuplicateOutput`

DXGI Desktop Duplication could not access the live desktop. Run from a normal interactive Windows terminal rather than a restricted sandbox or service session. Ensure the desktop is unlocked and the process is allowed to capture the display.

### Interactive desktop prerequisite failure

Unlock the session and run locally. Remote, disconnected, service, or noninteractive sessions may not expose an input desktop suitable for capture.

### Playback region is outside the first DXGI output

Adjust `Playback.Left` and `Playback.Top`, or use a display where the native `1574x866` video fits completely within the first output of the first hardware GPU adapter.

### Playback region is overlapped

Move or close any window covering the configured video rectangle. Avoid notifications, task switching, and mouse/keyboard activity over the region during the run.

### No `appsettings.json` found

Create the ignored root file from `appsettings.example.json`, pass `--settings`, or set `MHOOK_TEST_SETTINGS`.

### OCR initialization or inference failure

Verify that the model and dictionary are compatible, readable, and correctly configured. The tool creates one `CrnnOcrEngine` per run and performs one OCR attempt per line crop; it does not retry incorrect results.

### Host failure

Inspect the reported stable `log-latest.txt` path plus `tool.log`. The harness forcibly terminates the host process tree if graceful cleanup times out.
