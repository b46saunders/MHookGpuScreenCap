# ScreenCapHelper

ScreenCapHelper is an isolated .NET 9 WPF utility for selecting a screen region and copying monitor-local physical-pixel coordinates as compact JSON.

## Current Status

Phases 1 through 10 are complete and approved. Phase 11 desktop-integration test automation is planned but not started.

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

## Assign a Windows Shortcut Key

ScreenCapHelper does not remain resident or register a global hotkey. Configure the key through a Windows shortcut:

1. Publish the application and keep the entire `screencaphelper\publish` folder together.
2. In File Explorer, right-click `ScreenCapHelper.exe`, select **Show more options**, then **Create shortcut**.
3. Move the shortcut to a stable location, such as the Desktop or Start Menu Programs folder. Do not move only the executable away from `appsettings.json` and its native support DLLs.
4. Right-click the shortcut, select **Properties**, and open the **Shortcut** tab.
5. Select **Shortcut key**, press the desired key combination, then select **Apply**. Windows may expand a single letter or function key into a supported combination.
6. Launch once from the shortcut and confirm the overlay appears on the monitor containing the pointer.

The shortcut must remain in a Windows location that processes shortcut keys, normally the Desktop or Start Menu. Shortcut-key behavior can also be affected by Windows policy or another application already using the same combination.

## Known Constraints

- A selection is restricted to the monitor containing the mouse pointer when the process starts. Cross-monitor rectangles are not supported.
- Clipboard coordinates are local to that starting monitor, in physical pixels. They are not virtual-desktop coordinates, so `x` and `y` are never negative even when the monitor is left of or above the primary display.
- The overlay shows the live desktop and does not freeze or capture image pixels.
- The tool is launch-and-exit, has no tray process, and relies on an external Windows shortcut for a keyboard launcher.
- Publishing targets self-contained Windows x64 only. ARM64 and x86 packages are not produced.
- The .NET single-file option bundles managed application content, but WPF requires native support DLLs beside `ScreenCapHelper.exe`; deploy the whole publish folder.
- Focus loss, `Alt+Tab`, right-click, `Esc`, and zero-area selections cancel intentionally and preserve the clipboard.
- Actual desktop interaction, clipboard contention, monitor arrangement, and DPI alignment require manual Windows checks; unit tests cover the deterministic geometry, serialization, retry, logging, and lifecycle contracts.

## Manual Smoke-Test Checklist

Run these checks against `screencaphelper\publish\ScreenCapHelper.exe` on the intended Windows hardware:

1. Launch on each available monitor and confirm only the monitor containing the pointer dims.
2. Drag in all four directions and compare the preview label with the compact clipboard JSON.
3. Test a `1 x 1` selection, every monitor edge, and dragging beyond each edge; confirm the endpoint is clamped.
4. Test Windows scaling at 100%, 125%, 150%, and on mixed-DPI monitors where those configurations are available.
5. Seed the clipboard, then confirm `Esc`, right-click, click-without-drag, `Alt+Tab`, and focus loss cancel without changing it.
6. While one overlay is active, launch a second process and confirm no second overlay appears and the second process exits with code `2`.
7. Hold the Windows clipboard open from another process long enough to exhaust retries; confirm one error dialog includes the JSON and the process exits with code `3`.
8. Launch from a location where the process cannot write logs and confirm selection still works without a logging-error dialog.
9. In a writable deployment, confirm `log-latest.txt` appears beside the executable and is renamed to a timestamped `.old` file on the next launch.
10. Confirm no console window appears and no notification is shown after a successful copy.

Hardware-specific residual verification must be recorded rather than assumed. In particular, repeat checks 1 through 4 after changing monitor topology or adding scaling modes that were unavailable during development.

## Final Validation

Final validation on 2026-06-14 passed Release build and all 61 unit tests with 0 warnings, 0 errors, 0 failures, and 0 skipped tests. `publish.ps1` also passed when invoked from `C:\tmp` and produced the executable, matching `appsettings.json`, and the five required native WPF support DLLs.

Published desktop checks passed on the two attached displays:

- `\\.\DISPLAY1`: 3840 x 2160 at 144 DPI (150% scaling), origin `(0,0)`.
- `\\.\DISPLAY2`: 2560 x 1440 at 96 DPI (100% scaling), origin `(-2560,0)`.
- Exact successful selections on both displays produced the expected monitor-local JSON and exit code `0`.
- All four drag directions normalized correctly; a DPI-aware probe confirmed an exact `1 x 1` selection.
- `Esc`, right-click, zero-area release, and `Alt+Tab` preserved the clipboard and exited `1`.
- A concurrent launch created no second overlay and exited `2`.
- No console window or success notification appeared, no process remained after each check, and active logs contained flushed exit-code `0` and `1` shutdown records.
- Published logging created `log-latest.txt` beside the executable and rotated it on the next launch. Explicit Serilog assembly declarations are retained because bundled single-file applications cannot rely on dependency auto-discovery.

Residual hardware verification: 125% scaling was not available in the final monitor configuration, and no display was positioned right of, above, or below the primary display. Repeat the monitor-edge, overlay-alignment, and label-placement checks on those configurations when such hardware is available. Clipboard exhaustion, unwritable-log operation, one-dialog failure handling, and all four exit codes were previously exercised through controlled lifecycle probes during implementation and remained covered by the final automated suite and unchanged runtime paths.
