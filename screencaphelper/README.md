# ScreenCapHelper

ScreenCapHelper is an isolated .NET 9 WPF utility for selecting a screen region and eventually copying monitor-local physical-pixel coordinates as compact JSON. Interactive selection is implemented; clipboard output remains a later phase.

## Current Status

Phases 1 through 5 are complete and approved. Phase 6 implements input and cancellation and is awaiting approval.

Verification on 2026-06-14 passed in both Debug and Release: each build completed with 0 warnings and 0 errors, and each test run reported 53 passed, 0 failed, and 0 skipped. A two-monitor native input smoke suite also passed at 150% and 100% DPI.

## Implemented Domain Contracts

- Selection coordinates use monitor-local integer physical pixels and half-open endpoints.
- Drag endpoints are clamped to the monitor bounds and all four drag directions normalize to positive dimensions.
- Every nonzero rectangle is accepted, including `1 x 1`; zero width or height is rejected.
- DPI conversion handles horizontal and vertical scale factors independently.
- Selection JSON is serialized as lowercase compact text in `x`, `y`, `width`, `height` order with no trailing newline.
- Clipboard retry behavior is deterministic and testable through injected write and delay operations. Real clipboard access is deferred to Phase 7.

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
- Completion currently logs the selected rectangle and exits without changing the clipboard. Phase 7 adds clipboard output.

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
