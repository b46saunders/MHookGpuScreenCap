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

## Run All Current Tests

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

All current desktop integration tests:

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

## Generation Spec

`validate` and `generate` consume a separate generation spec containing manually chosen timestamps and line rectangles. Rectangles use native video-relative physical pixels; each region represents one OCR text line.

Example `Fixtures\example-capture.generate.json`:

```json
{
  "schemaVersion": 1,
  "videoWidth": 1574,
  "videoHeight": 866,
  "videoDurationMilliseconds": 10000,
  "checkpoints": [
    {
      "id": "intro",
      "timestampMilliseconds": 1500,
      "timingToleranceMilliseconds": 500,
      "regions": [
        {
          "id": "line-1",
          "rectangle": {
            "left": 100,
            "top": 650,
            "width": 900,
            "height": 80
          }
        }
      ]
    }
  ]
}
```

The timestamp, duration, and rectangle above are structural examples, not approved fixture values. Measure and review the real video before using them.

## Validate The Real Pipeline

`validate` checks settings and the generation spec, inspects desktop prerequisites, initializes OCR, launches the WPF host, loads the video, and seeks/captures/OCRs the first checkpoint. It does not create or modify an expected manifest.

```powershell
dotnet run --project tests\MHookGpuScreenCap.TestTools -- `
  validate `
  --settings .\appsettings.json `
  --spec .\Fixtures\example-capture.generate.json `
  --output .\TestResults\DesktopIntegration\phase3-validate
```

The specified validation output directory must be empty or absent.

## Generate A Full Draft Fixture

```powershell
dotnet run --project tests\MHookGpuScreenCap.TestTools -- `
  generate `
  --settings .\appsettings.json `
  --spec .\Fixtures\example-capture.generate.json `
  --output .\TestResults\DesktopIntegration\example-capture-draft
```

Full generation refuses to use a nonempty output directory. It never overwrites the approved fixture manifest.

Generated files include:

```text
TestResults/DesktopIntegration/example-capture-draft/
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
dotnet run --project tests\MHookGpuScreenCap.TestTools -- `
  generate `
  --settings .\appsettings.json `
  --spec .\Fixtures\example-capture.generate.json `
  --output .\TestResults\DesktopIntegration\example-capture-draft `
  --checkpoint intro `
  --checkpoint title
```

Targeted generation replaces only the named entries in `draft.expected.json` and preserves unrelated draft checkpoints. It still refuses to write directly into the approved fixture directory.

Review the draft JSON, OCR text, PNG crops, and diagnostics manually before promoting any files into `Fixtures`. Fixture promotion is intentionally not automated.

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

## Current Implementation Status

Implemented:

- Fast harness unit tests.
- WPF playback-host contract tests.
- Real DXGI capture-path test.
- Fixture-tool validation, full draft generation, and targeted draft regeneration.

Not implemented yet:

- Approved manifest-driven OCR checkpoint assertion tests.
- Continuous-playback milestone tests.
- Automated fixture promotion.
- CI workflow configuration.

The detailed architecture, decisions, phase history, and verification evidence remain in [plan-testharness.md](plan-testharness.md).
