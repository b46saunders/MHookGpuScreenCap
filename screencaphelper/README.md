# ScreenCapHelper

ScreenCapHelper is an isolated .NET 9 WPF utility for selecting a screen region and copying monitor-local physical-pixel coordinates as compact JSON.

## Current Status

Phases 1 through 9 are complete and approved. Phase 10 documentation and final validation work has not started.

Verification on 2026-06-14 passed in both Debug and Release: each build completed with 0 warnings and 0 errors, and each test run reported 61 passed, 0 failed, and 0 skipped. Runtime probes observed all four exit codes, exact clipboard output, silent success/cancellation, one-dialog failure handling, single-instance rejection, mutex reacquisition, and no console window. The earlier two-monitor input suite remains valid at 150% and 100% DPI.

## Implemented Domain Contracts

- Selection coordinates use monitor-local integer physical pixels and half-open endpoints.
- Drag endpoints are clamped to the monitor bounds and all four drag directions normalize to positive dimensions.
- Every nonzero rectangle is accepted, including `1 x 1`; zero width or height is rejected.
- DPI conversion handles horizontal and vertical scale factors independently.
- Selection JSON is serialized as lowercase compact text in `x`, `y`, `width`, `height` order with no trailing newline.
- Clipboard writes run on the WPF STA dispatcher and retry only transient `CLIPBRD_E_CANT_OPEN` contention through the shared bounded retry policy.

## Monitor Discovery

- The process declares Per-Monitor DPI Aware V2 through `app.manifest`.
- `MonitorService` selects the monitor nearest the physical cursor position and returns its device name, virtual-desktop physical bounds, and X/Y DPI.
- On the hardware checked during Phase 3, the service correctly distinguished a 150% primary display at `(0,0)` from a 100% non-primary display with a negative X origin.
- Startup resolves the pointer monitor and opens the interactive overlay on that monitor.

## Logging

- Logging configuration is loaded from `appsettings.json` with reload disabled.
- The active log is `log-latest.txt` beside `ScreenCapHelper.exe`.
- An existing active log is rotated at startup to `log-latest.YYYYMMDD-HHMMSS.old`; numeric suffixes avoid collisions.
- Default logging is Debug, with `Microsoft` and `System` reduced to Warning.
- File writes flush at one-second intervals and include machine name and thread ID enrichment.
- Log creation, rotation, configuration, or shutdown failures are nonfatal. The application continues without a log and does not show a logging-error dialog.

## Selection Behavior

- The topmost borderless overlay covers only the monitor under the pointer, including a monitor with a negative virtual-desktop origin.
- Rendering uses monitor-local physical-pixel state converted through independent X/Y DPI values.
- The selection interior remains clear over the live desktop; the surrounding monitor is dimmed by approximately 35% black.
- The selection uses a bright cyan two-physical-pixel outside border and a compact `x`, `y`, `h`, `w` label that stays within the monitor.
- Left drag captures the mouse, updates the live selection, clamps logical endpoints to the active monitor, and accepts every nonzero rectangle including `1 x 1`.
- `Esc`, right-click, zero-area release, `Alt+Tab`, focus loss, and unexpected capture loss cancel and close the overlay once.
- Middle/extra mouse buttons and non-`Esc` keys are ignored. The cursor is never confined.
- Completion serializes the selection through `System.Text.Json`, copies it as plain text, and exits without a success notification.
- The clipboard text is exactly `{"x":120,"y":80,"width":640,"height":480}` in lowercase property order, with no optional whitespace or trailing newline.
- `Esc`, right-click, and every other cancellation path leave the previous clipboard unchanged.
- If five clipboard attempts are exhausted, one error dialog includes the JSON that could not be copied, the previous clipboard is preserved, and the process exits with code `3`.

## Application Lifecycle

- A named per-session mutex prevents concurrent overlays. A second launch creates no window and exits immediately.
- Dispatcher, unobserved-task, and process-level exceptions route through one first-result-wins termination path, preventing duplicate dialogs and exit-code races.
- Graceful cleanup releases mouse capture, closes the overlay, flushes logging, releases the mutex, and shuts WPF down explicitly.
- Monitor/startup, clipboard, and unexpected failures show one concise error dialog. Success, cancellation, and second-instance rejection show no notification.
- Logging remains best-effort and never prevents capture or shutdown.

Exit codes:

| Code | Meaning |
| ---: | --- |
| `0` | Selection copied successfully |
| `1` | Cancellation, including a zero-area selection |
| `2` | Another ScreenCapHelper instance is active |
| `3` | Clipboard, startup/monitor, or unexpected failure |

## Prerequisites

- Windows
- .NET SDK `9.0.300` or a compatible `9.0.3xx` patch selected by the repository `global.json`

## Build and Test

Run from `screencaphelper`:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

The helper solution is independent of `MHookGpuScreenCap.sln` and does not reference existing repository projects.

## Publish

Run from any working directory:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\path\to\MHookGpuScreenCap\screencaphelper\publish.ps1
```

The process-scoped execution-policy bypass is only needed on systems that disallow direct `.ps1` execution. Where local policy permits scripts, run `screencaphelper\publish.ps1` directly.

The script restores through the repository `NuGet.Config`, builds and tests Release, then creates a `win-x64`, self-contained, single-file publication under `screencaphelper\publish`. It safely replaces only that exact generated directory and verifies `ScreenCapHelper.exe` and the source-matching `appsettings.json`.

The .NET 9 WPF publication currently contains the executable, `appsettings.json`, and five native WPF/runtime support DLLs. It contains no managed application DLL, `.deps.json`, or `.runtimeconfig.json`; supporting native files may vary with .NET servicing updates.
