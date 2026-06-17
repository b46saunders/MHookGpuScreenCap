# ScreenCapHelper

ScreenCapHelper is an isolated .NET 9 WPF utility for selecting a screen region and copying monitor-local physical-pixel coordinates as compact JSON.

## Current Status

The resident tray implementation described by `TRAY-APP-PLAN.md` is complete through Phase 5, with Phase 6 publishing and documentation validation awaiting approval. The process has a reusable dispatcher-owned capture lifecycle: overlays are created per request, and successful, cancelled, and recoverably failed sessions clean up and return to idle without shutting down WPF, closing Serilog, or releasing the instance mutex.

Normal startup is resident and windowless. A hidden top-level native control window registers fixed `Ctrl+Alt+P` as `MOD_CONTROL | MOD_ALT | MOD_NOREPEAT` with `VK_P`; each `WM_HOTKEY` request is posted to the WPF dispatcher and admitted only from idle. The registration remains owned while the process runs, and repeated or busy activations are discarded without queueing a later capture.

The resident process now owns a WinForms tray icon and stable `Capture`, `Retry Hotkey`, separator, and `Exit` menu. `Capture` shows `Ctrl+Alt+P`, remains disabled through startup and while a capture is active, and runs only after the context menu closes. Left-click and double-click have no action. Opening the menu during capture naturally deactivates and cancels the overlay before the process returns to idle.

Initial hotkey registration failure is recoverable: the tooltip changes to `ScreenCapHelper - hotkey unavailable`, one informational balloon is requested, tray capture remains usable, and `Retry Hotkey` becomes enabled. Successful explicit retry restores the healthy tooltip, disables retry, and requests the `Ctrl+Alt+P is now active` balloon. Explorer shell recreation is handled through the registered `TaskbarCreated` message and restores tray visibility.

The desktop harness launches a resident Release process, starts captures through the fixed hotkey and real tray menu, asserts return to idle between sessions, and performs normal shutdown through tray `Exit` using Windows UI Automation. Fixture cleanup tracks only processes it launched; forced termination is failure cleanup only. Phase 6 Debug and Release verification on 2026-06-15 built with 0 warnings/errors and passed all 114 unit tests in each configuration. This host could drive the overlay but exposed no clickable UI Automation point for the notification-area icon, so two clean desktop passes remain required on the dedicated unlocked interactive runner.

## Tray UI

- The embedded application/tray icon contains black-square, thin-white-outline frames at 16, 20, 24, 32, 40, 48, and 256 pixels.
- Healthy tooltip: `ScreenCapHelper - Ctrl+Alt+P to capture`.
- Failure tooltip: `ScreenCapHelper - hotkey unavailable`.
- `Capture` resolves the monitor nearest the pointer only after the context menu has closed.
- `Retry Hotkey` is always visible. It is disabled while registration is healthy and enabled after a failed initial attempt or retry.
- `Exit` remains available while capturing or while app-owned error UI is open. It immediately begins final cleanup without confirmation.
- Informational tray balloons have no blocking fallback and therefore obey Windows notification suppression settings.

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
- If five clipboard attempts are exhausted, one app-owned blocking error dialog includes the JSON that could not be copied. The previous clipboard is preserved, capture requests remain rejected while the dialog is open, and dismissal returns the resident process to idle.

## Application Lifecycle

- A named per-session mutex remains owned for the resident process lifetime. A second launch creates no window and exits immediately.
- The native control surface is a zero-size hidden top-level `HwndSource`, with tool-window and no-activate styles. It has no taskbar button or `Alt+Tab` presence and receives hotkey, session, and `TaskbarCreated` shell messages.
- The fixed `Ctrl+Alt+P` registration is attempted once after the hidden window is created. Messages received before registration are ignored, so holding the shortcut during startup does not request a capture.
- Tray infrastructure is created before the first hotkey registration attempt. Registration availability is independent of capture-session state; failure leaves the process idle and recoverable through explicit retry, with no timer or polling loop.
- The dispatcher-owned lifecycle distinguishes `Starting`, `Idle`, `Capturing`, `ReportingError`, and `Exiting`. Exactly one request is admitted from idle; requests while busy are discarded rather than queued.
- Monitor discovery and overlay startup failures are logged, request one non-blocking tray balloon, fully clean the failed session, and return to idle.
- Session cleanup releases mouse capture, closes the overlay, and disposes capture cancellation state before returning to idle. It does not flush logging, release the mutex, or call WPF `Shutdown`.
- Tray `Exit` and Windows session ending select normal exit code `0`. Final cleanup first enters `Exiting`, cancels active clipboard work, closes app-owned dialogs and overlays where possible, unregisters the hotkey, removes the tray icon, disposes the hidden native window, flushes logging, releases the mutex, and shuts down WPF.
- Final cleanup is ordered, idempotent, and best effort. Dialog, overlay, hotkey, tray, message-window, logging, and mutex failures are logged where possible and do not prevent later cleanup steps.
- `ApplicationTerminationGate` remains first-result-wins and is reserved for final process termination. Capture success and ordinary cancellation do not select an exit code.
- Fatal startup, dispatcher, unobserved-task, and process-level failures select exit code `3`, report once where possible, and run the same final cleanup path.
- Logging remains best-effort and never prevents capture or shutdown.

Current final process exit codes:

| Code | Meaning |
| ---: | --- |
| `0` | Normal tray `Exit` or Windows session shutdown |
| `2` | Another ScreenCapHelper instance is active |
| `3` | Fatal startup or unhandled process failure |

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

`ScreenCapHelper.DesktopTests` now exercises the resident tray contract. It requires an unlocked interactive desktop with exclusive global input and UI Automation access; restricted agent sessions do not provide that capability.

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

The script restores through the repository `NuGet.Config`, builds the isolated solution, runs the 114-test headless unit project in Release, then creates a `win-x64`, self-contained, single-file publication under `screencaphelper\publish`. Desktop tests are deliberately excluded because publishing must not require an unlocked interactive session. The script safely replaces only that exact generated directory and verifies `ScreenCapHelper.exe` and the source-matching `appsettings.json`.

The .NET 9 WPF publication currently contains the executable, `appsettings.json`, and five native WPF/runtime support DLLs. It contains no managed application DLL, `.deps.json`, or `.runtimeconfig.json`; supporting native files may vary with .NET servicing updates.

Deploy the entire `publish` directory without renaming or removing adjacent files. Launch `ScreenCapHelper.exe`; no .NET Desktop Runtime installation is required on a Windows x64 target.

## Troubleshooting

- If `Ctrl+Alt+P` does nothing and the tooltip says `hotkey unavailable`, use tray `Capture` or release the conflicting shortcut in the other application and select `Retry Hotkey`.
- If no tray icon is visible, check the notification-area overflow menu. If the process is already running, a second launch exits silently with code `2`.
- If capture cancels immediately, keep the overlay foreground; focus loss, `Alt+Tab`, opening the tray menu, and mouse-capture loss are intentional cancellation paths.
- If JSON cannot be copied after retries, the error dialog contains the uncopied JSON. Close it after copying the text manually; the application then returns to idle.
- Check `log-latest.txt` beside the executable for monitor, capture, clipboard, hotkey, and shutdown diagnostics. Logging failures do not stop the application.
- For deployment failures, confirm that `ScreenCapHelper.exe`, `appsettings.json`, and all five emitted native DLLs remain together and that the target OS is Windows x64.

## Current Invocation

A normal launch creates the tray icon without a startup balloon and waits for a fresh `Ctrl+Alt+P` activation or tray `Capture`. Each accepted request resolves the monitor currently nearest the pointer and starts one capture session. There is no command-line immediate-capture compatibility mode.

## Known Constraints

- A selection is restricted to the monitor containing the mouse pointer when that capture request starts. Cross-monitor rectangles are not supported.
- Clipboard coordinates are local to that starting monitor, in physical pixels. They are not virtual-desktop coordinates, so `x` and `y` are never negative even when the monitor is left of or above the primary display.
- The overlay shows the live desktop and does not freeze or capture image pixels.
- The process-level desktop suite drives global input and the notification area, so it must run serially on an exclusive unlocked Windows desktop.
- Publishing targets self-contained Windows x64 only. ARM64 and x86 packages are not produced.
- The .NET single-file option bundles managed application content, but WPF requires native support DLLs beside `ScreenCapHelper.exe`; deploy the whole publish folder.
- Focus loss, `Alt+Tab`, `Alt+F4`, unexpected close, right-click, `Esc`, and zero-area selections cancel intentionally and preserve the clipboard.
- Desktop-global behavior requires an unlocked interactive session and cannot run on a service-session or headless hosted runner.

## Manual Smoke-Test Checklist

The desktop suite automates the resident contract, including tray `Capture` and tray `Exit`. Retain these manual visual checks:

1. Confirm the black-square icon and white outline remain readable in light and dark taskbar modes, and that the menu order and shortcut text are stable.
2. Confirm left-click and double-click do nothing, right-click opens the standard menu, and tray `Capture` starts only after the menu closes.
3. Confirm opening the tray menu during capture cancels the overlay and returns to idle, while `Exit` remains available.
4. Where a controlled hotkey conflict is available, confirm the failure tooltip/balloon/manual Capture behavior and explicit retry transition.
5. Confirm tray `Exit` closes an active overlay or clipboard-error dialog immediately, preserves clipboard content for cancelled work, and removes the tray icon.
6. Repeat visual alignment and edge-placement checks on 125% scaling and monitors positioned right of, above, or below the primary when those configurations become available.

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
