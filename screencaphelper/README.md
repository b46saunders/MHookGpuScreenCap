# ScreenCapHelper

ScreenCapHelper is an isolated .NET 9 WPF utility for selecting a screen region and copying monitor-local physical-pixel coordinates as compact JSON.

## Current Status

The tray conversion described by `TRAY-APP-PLAN.md` is in Phase 1. The process now has a reusable dispatcher-owned capture lifecycle: overlays are created per request, and successful or cancelled sessions clean up and return to idle without shutting down WPF, closing Serilog, or releasing the instance mutex.

Phase 1 intentionally has no production hotkey or tray UI. A tightly constrained startup-dispatched request opens one overlay so the capture path remains manually exercisable. After that session completes, the process remains resident and idle with no invocation surface; Phase 2 removes this temporary path when the hidden native window and global hotkey are added.

Verification on 2026-06-15 built Debug and Release with 0 warnings and 0 errors. The focused unit suite passed 70 tests in each configuration. The solution-level command also discovered the legacy desktop suite, but this restricted session denied `GetCursorPos` before application launch; both configurations therefore reported 54 desktop failures and 4 skips. Those one-shot desktop workflows remain scheduled for Phase 5 conversion and require an unlocked interactive desktop with exclusive input and clipboard control.

Phase 1 verification on 2026-06-15 built Debug and Release with 0 warnings and 0 errors. The focused unit project passed 70 tests in each configuration. The required solution test commands also ran, but the unchanged desktop project could not initialize in the restricted agent session because global cursor access returned `Access is denied`; those one-shot desktop expectations are deferred to tray Phase 5.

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
- Every accepted capture request resolves the current pointer monitor and creates a new interactive overlay on that monitor.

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
- `Esc`, right-click, zero-area release, `Alt+Tab`, focus loss, unexpected capture loss, `Alt+F4`, and unexpected overlay closure cancel and close the overlay once.
- Middle/extra mouse buttons and non-`Esc` keys are ignored. The cursor is never confined.
- Completion serializes the selection through `System.Text.Json`, copies it as plain text, closes the overlay, and returns the resident process to idle without a success notification.
- The clipboard text is exactly `{"x":120,"y":80,"width":640,"height":480}` in lowercase property order, with no optional whitespace or trailing newline.
- `Esc`, right-click, and every other cancellation path leave the previous clipboard unchanged.
- If five clipboard attempts are exhausted, one error dialog includes the JSON that could not be copied and the previous clipboard is preserved. Converting this legacy fatal path into a recoverable resident-session outcome is deliberately deferred to Phase 4.

## Application Lifecycle

- A named per-session mutex remains owned for the resident process lifetime. A second launch creates no window and exits immediately.
- The dispatcher-owned lifecycle distinguishes `Starting`, `Idle`, `Capturing`, `ReportingError`, and `Exiting`. Exactly one request is admitted from idle; requests while busy are discarded rather than queued.
- Session cleanup releases mouse capture and closes the overlay before returning to idle. It does not flush logging, release the mutex, or call WPF `Shutdown`.
- `ApplicationTerminationGate` remains first-result-wins and is reserved for final process termination. Capture success and ordinary cancellation do not select an exit code.
- Dispatcher, unobserved-task, and process-level exceptions retain the final fatal termination path. Broader resident error-policy conversion is deferred to Phase 4.
- Logging remains best-effort and never prevents capture or shutdown.

Current final process exit codes:

| Code | Meaning |
| ---: | --- |
| `0` | Normal final resident-process exit (production exit UI arrives in later phases) |
| `2` | Another ScreenCapHelper instance is active |
| `3` | Fatal startup, clipboard, or unexpected process failure pending Phase 4 policy conversion |

Selection success and ordinary cancellation are session outcomes and do not terminate the owner process.

## Prerequisites

- Windows
- .NET SDK `9.0.300` or a compatible `9.0.3xx` patch selected by the repository `global.json`

## Build and Test

Run the fast headless suite from `screencaphelper`:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test tests\ScreenCapHelper.Tests\ScreenCapHelper.Tests.csproj --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test tests\ScreenCapHelper.Tests\ScreenCapHelper.Tests.csproj --no-restore --no-build --configuration Release
```

The helper solution is independent of `MHookGpuScreenCap.sln` and does not reference existing repository projects.

## Desktop Integration Tests

`ScreenCapHelper.DesktopTests` still describes the completed one-shot baseline. Its process-exit expectations are intentionally deferred for conversion in tray Phase 5, and it is not Phase 1 acceptance evidence. It also requires an unlocked interactive desktop with exclusive global input access, which restricted agent sessions do not provide.

The project launches the normal Release build output and drives the real WPF process through Win32 input, window, monitor, clipboard, mutex, and dialog APIs. It does not invoke `publish.ps1` or inspect deployment output.

Run it only in an unlocked interactive Windows session with exclusive control of the pointer, focus, and clipboard:

```powershell
dotnet test tests\ScreenCapHelper.DesktopTests\ScreenCapHelper.DesktopTests.csproj `
  --no-restore --no-build --configuration Release `
  --filter Category=DesktopIntegration
```

The project is serialized globally and restores the cursor, clipboard text where representable, foreground window, clipboard locks, suite-owned temporary files, and launched processes during cleanup. Optional monitor topology and 100%, 125%, and 150% DPI capabilities are reported as explicit skips when absent.

CI uses `.github/workflows/screencaphelper-desktop-tests.yml` and requires a self-hosted runner labeled `interactive-desktop` and `screencaphelper-exclusive`. That account must auto-log on to an unlocked desktop with sleep, automatic locking, screen saver, display power-off, and disruptive notifications disabled.

## Publish

Run from any working directory:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\path\to\MHookGpuScreenCap\screencaphelper\publish.ps1
```

The process-scoped execution-policy bypass is only needed on systems that disallow direct `.ps1` execution. Where local policy permits scripts, run `screencaphelper\publish.ps1` directly.

The script restores through the repository `NuGet.Config`, builds and tests Release, then creates a `win-x64`, self-contained, single-file publication under `screencaphelper\publish`. It safely replaces only that exact generated directory and verifies `ScreenCapHelper.exe` and the source-matching `appsettings.json`.

The .NET 9 WPF publication currently contains the executable, `appsettings.json`, and five native WPF/runtime support DLLs. It contains no managed application DLL, `.deps.json`, or `.runtimeconfig.json`; supporting native files may vary with .NET servicing updates.

## Temporary Phase 1 Invocation

A normal launch currently queues exactly one capture request after startup. This is a temporary internal bridge only: it is not a compatibility mode, command-line contract, or final user interface. Phase 2 removes it when `Ctrl+Alt+P` and the hidden native control window provide repeatable production invocation.

## Known Constraints

- A selection is restricted to the monitor containing the mouse pointer when that capture request starts. Cross-monitor rectangles are not supported.
- Clipboard coordinates are local to that starting monitor, in physical pixels. They are not virtual-desktop coordinates, so `x` and `y` are never negative even when the monitor is left of or above the primary display.
- The overlay shows the live desktop and does not freeze or capture image pixels.
- The process is resident after its temporary initial capture, but Phase 1 has no hotkey, tray icon, menu, tooltip, notification, or normal user-facing exit command.
- Publishing targets self-contained Windows x64 only. ARM64 and x86 packages are not produced.
- The .NET single-file option bundles managed application content, but WPF requires native support DLLs beside `ScreenCapHelper.exe`; deploy the whole publish folder.
- Focus loss, `Alt+Tab`, `Alt+F4`, unexpected close, right-click, `Esc`, and zero-area selections cancel intentionally and preserve the clipboard.
- Desktop-global behavior requires an unlocked interactive session and cannot run on a service-session or headless hosted runner.

## Manual Smoke-Test Checklist

The existing desktop suite still encodes the superseded one-shot exit contract and is scheduled for conversion in tray Phase 5. During Phase 1, use only safe visual checks and terminate the resident process through controlled test cleanup:

1. Confirm the dimming opacity, clear selection interior, cyan border thickness/placement, crosshair, and coordinate-label placement are visually acceptable.
2. Confirm success or cancellation removes the overlay while the owner process remains alive and no success notification appears.
3. Repeat visual alignment and edge-placement checks on 125% scaling and monitors positioned right of, above, or below the primary when those configurations become available.

## Historical One-Shot Validation

The following evidence was recorded for the one-shot baseline on 2026-06-14. It remains useful for unchanged geometry, DPI, JSON, clipboard, visual, and mutex contracts, but its process-exit assertions are superseded by the resident Phase 1 lifecycle.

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
