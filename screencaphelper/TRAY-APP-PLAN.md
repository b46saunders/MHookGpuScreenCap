# ScreenCapHelper Tray Application Plan

## Purpose

Convert the existing isolated .NET 9 WPF `ScreenCapHelper` from a launch-and-exit utility into a long-lived Windows tray application.

The resident application starts without showing a window, registers `Ctrl+Alt+P`, and waits. A hotkey press or tray `Capture` command starts the existing rectangle-selection workflow. Success, cancellation, and recoverable failure end only that capture session; the application returns to idle and waits for another request. The process exits only through tray `Exit`, normal Windows session shutdown, rejected duplicate startup, or a fatal application failure.

This document is the source of truth for the tray conversion. The existing `PLAN.md`, `README.md`, and desktop-test plan describe the currently implemented one-shot application and must be updated phase by phase as the new behavior is built.

## Existing Baseline

Preserve the current tested contracts unless this plan explicitly changes them:

- .NET 9 WPF, Per-Monitor DPI Aware V2, self-contained `win-x64` publishing.
- Selection occurs on the monitor nearest the pointer when capture starts.
- Coordinates are monitor-local integer physical pixels with half-open endpoints.
- Dragging is clamped to the selected monitor and works in all four directions.
- Every nonzero rectangle, including `1 x 1`, is accepted.
- Successful output is compact lowercase JSON in `x`, `y`, `width`, `height` order with no trailing newline.
- Cancellation preserves the clipboard.
- Clipboard retry behavior and the exhausted-retry dialog containing the uncopied JSON remain intact.
- The overlay appearance, DPI conversion, pointer behavior, and input rules remain intact except where this plan adds `Alt+F4` cancellation explicitly.
- Logging remains best effort and never prevents capture or shutdown.
- The helper remains isolated from `MHookGpuScreenCap.sln` and existing repository projects.
- The existing per-session single-instance mutex remains; machine-global mutex and ACL work are excluded.

## User Experience

### Startup And Idle

- A normal launch creates no main window, taskbar button, or `Alt+Tab` entry.
- The tray icon appears without a startup balloon.
- Normal tooltip: `ScreenCapHelper - Ctrl+Alt+P to capture`.
- The fixed global hotkey is `Ctrl+Alt+P`, registered as `MOD_CONTROL | MOD_ALT | MOD_NOREPEAT` with `VK_P`.
- The application waits indefinitely for a hotkey press, tray command, session shutdown, or fatal failure.
- A second launch in the same Windows session exits silently and does not disturb the owner.

### Tray UI

Use WinForms `NotifyIcon` and `ContextMenuStrip` without a third-party dependency. The menu contains only:

1. `Capture`, showing `Ctrl+Alt+P` as shortcut text.
2. `Retry Hotkey`, normally visible but disabled.
3. A separator.
4. `Exit`.

Left-click and double-click on the tray icon do nothing. Right-click opens the menu. `Capture` is disabled whenever startup is incomplete or the application is busy. `Exit` remains available during capture and app-owned error UI.

The embedded application/tray icon is a black square with a thin white outline and standard Windows icon sizes: `16`, `20`, `24`, `32`, `40`, `48`, and `256` pixels.

### Capture Cycle

- A request is accepted only from idle. Simultaneous or repeated requests are discarded rather than queued.
- Tray `Capture` is dispatched only after its context menu closes.
- The pointer monitor is resolved for every new capture.
- The overlay is activated and receives foreground keyboard focus.
- While capture is active, repeated hotkey activations are ignored.
- Opening the tray menu during capture causes normal focus-loss cancellation; the application then returns to idle.
- Success copies JSON silently, closes the overlay, logs the result, and returns to idle.
- `Esc`, right-click, zero-area release, `Alt+Tab`, focus loss, mouse-capture loss, `Alt+F4`, and unexpected overlay closure cancel only the current capture, preserve the clipboard, and return to idle.
- The application remains busy until serialization, clipboard work or error reporting, overlay cleanup, and session cleanup finish.

### Hotkey Failure

- Initial hotkey registration failure is recoverable and does not fail startup.
- Show a tray balloon explaining that the hotkey could not be registered. Do not fall back to a blocking dialog if Windows suppresses it.
- Failure tooltip: `ScreenCapHelper - hotkey unavailable`.
- Enable `Retry Hotkey`; tray `Capture` remains usable.
- Do not retry periodically or poll registration state.
- On a successful explicit retry, restore the normal tooltip, disable `Retry Hotkey`, and show a brief balloon: `Ctrl+Alt+P is now active`.

### Errors And Shutdown

- Monitor discovery and capture-start failures are recoverable: log, show one tray balloon when possible, clean up, and return to idle.
- Exhausted clipboard retries retain one blocking error dialog containing the uncopied JSON. While it is open, capture requests are ignored.
- `Exit` closes active overlays and app-owned dialogs where possible, preserves the clipboard for cancelled work, unregisters the hotkey, removes the tray icon, disposes the hidden message window, flushes logging, releases the mutex, and exits without confirmation.
- Windows sign-out or session shutdown performs the same cleanup and exits normally.
- Failure to unregister the hotkey does not block shutdown; log it and continue.
- Forced termination relies on Windows to release process-owned resources; no special recovery is required.
- Fatal startup failure before usable tray infrastructure shows one blocking error dialog where possible, logs where possible, and exits with code `3`.

## Process Exit Codes

Exit codes describe only the final resident-process outcome:

| Code | Meaning |
| ---: | --- |
| `0` | Normal tray `Exit` or Windows session shutdown |
| `2` | Another instance already owns the existing per-session mutex |
| `3` | Fatal startup or unhandled process failure |

Capture success, cancellation, hotkey-registration failure, capture-start failure, and clipboard failure are capture-session outcomes. They are logged and reported as specified but do not determine the eventual process exit code.

## Runtime State Model

Implement an explicit reusable application/session state model. Exact type names may follow repository conventions, but behavior must distinguish at least:

- `Starting`: infrastructure is not ready; capture is disabled.
- `Idle`: capture may begin.
- `Capturing`: an overlay session is active.
- `ReportingError`: app-owned blocking error UI is active.
- `Exiting`: no new work is accepted and final cleanup is in progress.

Hotkey availability is an independent state reflected by registration ownership, tooltip text, and the `Retry Hotkey` command.

All capture requests must be serialized on the WPF dispatcher. The transition from idle to capturing must admit exactly one request. Keep the hotkey registered throughout capture and reject messages received outside idle.

Do not reuse `ApplicationTerminationGate` as a capture-session gate. It remains a one-shot primitive for final process termination. Add a separate reusable capture-session coordinator/state machine.

## Architecture

The implementation should introduce responsibilities along these lines while respecting established project patterns:

- Application lifetime coordinator: startup ordering, state transitions, capture sessions, recoverable errors, and final shutdown.
- Hidden native message window: receives `WM_HOTKEY`, session/shell messages, and the registered `TaskbarCreated` message without appearing in the taskbar or `Alt+Tab`.
- Global hotkey service: registers/unregisters `Ctrl+Alt+P`, reports failure, and supports explicit retry.
- Tray service: owns `NotifyIcon`, stable menu layout, tooltip state, balloons, and tray disposal.
- Capture-session coordinator: creates one overlay on demand and converts every terminal overlay path into success, cancellation, or recoverable failure without ending the process.
- Existing monitor, geometry, serialization, clipboard, overlay, logging, mutex, and final termination components should be reused wherever their contracts still fit.

Explorer restart recovery must handle the shell's registered `TaskbarCreated` message and restore the tray icon. This behavior should be unit-tested without restarting Explorer in desktop automation.

## Decision Record

The following records the complete design interview. An answer of `Yes` means the recommended answer was accepted unless a replacement answer is written explicitly.

1. **After any ordinary cancellation, return to waiting?** Yes. Cancellation ends only the capture session.
2. **Hotkey pressed while the overlay is active?** Ignore it; allow one session with no queue or restart.
3. **Hotkey already owned by another application at startup?** Keep running, notify once, and expose `Retry Hotkey`.
4. **Only one tray instance per Windows user session?** Yes.
5. **Visible startup confirmation?** Tray icon and tooltip only; no balloon or window.
6. **Tray menu contents?** `Capture`, conditional-state `Retry Hotkey`, and `Exit`.
7. **Survive clipboard or capture-start failure?** Yes; report, clean up, and return to waiting. Only fatal process failures terminate.
8. **`Exit` during active capture?** Cancel immediately, preserve clipboard, unregister, remove tray icon, and exit without confirmation.
9. **Windows shutdown/sign-out behavior?** Clean shutdown without prompts.
10. **Fixed or configurable shortcut?** Fixed `Ctrl+Alt+P`; no settings UI or configuration.
11. **Launch automatically at Windows sign-in?** No.
12. **Left-click or double-click tray behavior?** User overrode the recommendation: both do nothing.
13. **Tray menu accessible during capture?** Yes; opening it triggers the existing focus-loss cancellation behavior.
14. **How to report hotkey-registration failure?** Tray balloon, not blocking dialog; manual tray capture remains available.
15. **Successful capture confirmation?** None; silently return to waiting.
16. **Tray `Capture` while hotkey is unavailable?** It works normally.
17. **Tray implementation technology?** Built-in WinForms `NotifyIcon` and `ContextMenuStrip`; no third-party package.
18. **Final shutdown menu label?** `Exit`.
19. **Notify after successful hotkey retry?** Yes, with a brief success balloon.
20. **Show `Retry Hotkey` while registration is healthy?** Keep it visible but disabled for stable layout.
21. **Warning-state tray icon?** No; balloon, tooltip, and retry state are enough.
22. **Logging rotation and capture-session logs?** Rotate once at process startup; all sessions use the same active log.
23. **Meaning of process exit codes?** Final process outcomes only: `0` normal, `2` duplicate, `3` fatal.
24. **Does initial hotkey failure count as successful startup?** Yes; later normal exit returns `0`.
25. **Unregister hotkey during capture?** No; keep it registered and ignore activations while busy.
26. **Persist selected rectangle outside clipboard?** No.
27. **Recover tray icon after Explorer restart?** Yes, through `TaskbarCreated` handling.
28. **Monitor chosen for tray `Capture`?** Monitor containing/nearest the pointer when the command executes.
29. **Overlay foreground activation and focus?** Yes.
30. **Capture requested while locked, signing out, or without an interactive desktop?** Recoverable start failure unless the session is ending.
31. **Pause/disable-capture feature?** No.
32. **Indicate active capture?** Disable `Capture`; no balloon, icon change, or extra status.
33. **Use `MOD_NOREPEAT`?** Yes.
34. **Hotkey key identity?** Win32 `VK_P`.
35. **Windowless explicit WPF lifetime?** Yes; hidden message window plus tray icon, overlays on demand.
36. **Keep `Exit` available while app-owned notification/error UI exists?** Yes; shutdown must not wait indefinitely.
37. **Icon source?** Embed a dedicated icon for tray and application use.
38. **Existing icon asset?** No; generate a black square.
39. **Contrasting icon border?** Yes; thin white outline.
40. **Multiple Windows user sessions simultaneously?** User initially answered no, leading to a global-mutex branch.
41. **If another Windows session owns a proposed global instance, should launch exit silently?** Initially yes.
42. **If global mutex access fails, should that be fatal?** Initially yes.
43. **Cross-privilege ACL for the proposed global mutex?** This branch was withdrawn. User instructed: ignore machine-wide global mutex work. Final decision is the existing per-session mutex with no global namespace or ACL changes.
44. **Should a duplicate launch draw attention to the existing icon?** No; exit silently.
45. **Tooltip change on hotkey failure?** Yes: `ScreenCapHelper - hotkey unavailable`; restore normal text after retry.
46. **Show shortcut text beside tray `Capture`?** Yes, show `Ctrl+Alt+P`.
47. **Conflict between menu access and focus-loss cancellation?** Accept cancellation when the tray menu opens; capture is idle by the time the menu is usable.
48. **Preserve command-line launch-and-exit compatibility?** No; every normal launch starts the resident app.
49. **Keep portable installer-free publishing?** Yes; self-contained `win-x64` folder with required adjacent files.
50. **Update tests for a long-lived process?** Yes; exercise repeated cycles and final tray exit.
51. **How should core desktop tests invoke `Exit`?** Through the actual tray context menu via Windows UI Automation; test-only shutdown is cleanup-only.
52. **Desktop-test Explorer restart recovery?** Unit-test message handling; do not restart Explorer on the test machine.
53. **Notification suppression behavior?** Obey Windows settings; informational balloons have no blocking fallback.
54. **Which recoverable failures use dialogs versus balloons?** Clipboard exhaustion uses a blocking dialog with JSON; capture-start/monitor failures use balloons.
55. **Capture requests while a blocking app-owned dialog is open?** Ignore them; treat the app as busy while keeping `Exit` available.
56. **`Exit` while clipboard-error dialog is open?** Close the dialog automatically and shut down.
57. **Automatic hotkey retry?** No; explicit tray retry only.
58. **Detect unexpected loss of registration by polling?** No.
59. **Exit confirmation?** No.
60. **Persistent settings/state?** None; logs are the only persisted output.
61. **`About` or version menu item?** No.
62. **Fatal startup reporting before tray exists?** One blocking error dialog where possible, log, exit `3`.
63. **Windows session ending while capture is active?** Normal exit `0`; cancel capture and preserve clipboard.
64. **Retain log names and rotation?** Yes: `log-latest.txt` and existing timestamped rotation at process startup.
65. **Create tray before attempting hotkey registration?** Yes, so failure can be represented through tray UI.
66. **Accept capture before startup completes?** No; keep `Capture` disabled until initialization and first registration attempt finish.
67. **Several nearly simultaneous idle requests?** Exactly one begins; discard the rest.
68. **Become idle before clipboard/error/cleanup completes?** No; remain busy until the session is fully resolved.
69. **Hotkey unregistration failure during shutdown?** Log and continue; process exit releases it.
70. **Special handling for Task Manager termination?** No.
71. **Display name in UI?** `ScreenCapHelper` everywhere.
72. **Localization?** English only for this version.
73. **Hotkey while tray context menu is open?** Ignore it until the menu closes.
74. **`Esc` while idle?** No effect; only `Ctrl+Alt+P` is globally registered.
75. **Tray capture dispatch timing?** Queue it after the menu closes, then resolve monitor and activate overlay.
76. **Capture immediately if shortcut is held during startup?** No; wait for a fresh press.
77. **Fullscreen/elevated applications?** Support normal/fullscreen apps; do not elevate or bypass Windows privilege isolation.
78. **Dormant future auto-start switch?** No; omit startup registration code and UI entirely.
79. **Reuse `ApplicationTerminationGate` per capture?** No; add a reusable capture-session state machine and reserve the gate for process termination.
80. **Do recoverable failures poison later sessions?** No; later requests start fresh.
81. **Restore clipboard when the tray app exits?** No; successful JSON remains on the clipboard.
82. **Idle taskbar or `Alt+Tab` presence?** None.
83. **`Alt+F4` during capture?** Cancel only the capture and return to idle.
84. **Update documentation from the one-shot contract?** Yes: `README.md`, `PLAN.md`, lifecycle/exit codes, publish guidance, and smoke tests.
85. **Failure to create tray icon or hidden message window?** Fatal startup failure, cleanup, and exit `3`.
86. **Unexpected overlay close path?** Normalize to cancellation; never exit the tray process.
87. **Acceptance baseline?** The user accepted this full design as implementation acceptance criteria while preserving all unchanged coordinate, DPI, clipboard JSON, and overlay contracts.

The interview called the final acceptance question “eighty-sixth” after numbering drift. It is retained above as item 87 so no asked question or accepted answer is omitted.

## Implementation Workflow

The work orchestrator must assign one phase at a time to a fresh worker agent. Every worker reads this document in full before acting and implements only its assigned phase.

For every phase:

1. Mark only the assigned phase `In progress` before implementation.
2. Inspect current repository state and preserve unrelated user changes.
3. Implement only that phase. Do not pull later work forward unless strictly required to compile or verify the current phase.
4. Add focused automated coverage proportional to the changed behavior.
5. Run the isolated restore/build and focused unit-test sequence sequentially. Warnings are errors.
6. Do not run, repair, or use the existing solution-level desktop tests as a gate during Phases 1 through 4. They intentionally retain the obsolete one-shot process contract and will remain broken while the resident application is assembled.
7. Update this plan's phase notes with factual files, decisions, commands, counts, observations, deferrals, and blockers.
8. Update `README.md` and other affected documentation so it describes the repository as actually implemented at that phase.
9. Set the phase to `Awaiting approval`, present exact results, and stop.
10. Do not begin another phase until the user approves. If asked, commit only the phase's intended changes, verify the commit, update the notes with its hash, and then mark the phase `Complete`.

Standard verification for Phases 1 through 4 from `screencaphelper`:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test tests\ScreenCapHelper.Tests\ScreenCapHelper.Tests.csproj --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test tests\ScreenCapHelper.Tests\ScreenCapHelper.Tests.csproj --no-restore --no-build --configuration Release
```

Run these sequentially because the configurations share outputs and prior parallel runs caused file contention. Ignore the existing `ScreenCapHelper.DesktopTests` project until the application implementation phases are complete. Convert and add the desktop suite back to verification only in Phase 5, then run it as part of final Phase 6 validation. Do not spend intermediate phases fixing assertions that are expected to remain incompatible with the evolving resident lifecycle.

### Phase Notes Convention

After each phase, add a `Phase N Implementation Notes` subsection beneath that phase and record:

- Actual files and behavior changed.
- Material implementation decisions.
- Work deliberately deferred.
- Exact restore, build, test, publish, and manual commands.
- Date, pass/fail/skip totals, warnings/errors, and runtime observations.
- External blockers and residual checks.
- Commit hash after a user-approved phase commit.

Do not describe planned work as completed work.

## Progress Tracker

| Phase | Status | Verification | User approval |
| ---: | --- | --- | --- |
| 1. Resident lifetime and reusable capture orchestration | Complete | Debug/Release unit: 70 passed | Approved 2026-06-15 |
| 2. Hidden message window and global hotkey | Complete | Debug/Release unit: 86 passed | Approved 2026-06-15 |
| 3. Tray UI, icon, notifications, and Explorer recovery | Complete | Debug/Release unit: 102 passed | Approved 2026-06-15 |
| 4. Recoverable errors and final shutdown | Complete | Debug/Release unit: 114 passed | Approved 2026-06-15 |
| 5. Unit and desktop integration test conversion | Complete | Release build: 0 warnings/errors; unit: 114 passed; desktop blocked by host cursor access | Approved 2026-06-15 |
| 6. Publishing, documentation, and final validation | Not started | Pending | Pending |

Allowed statuses: `Not started`, `In progress`, `Blocked`, `Awaiting approval`, and `Complete`.

## Phase 1: Resident Lifetime And Reusable Capture Orchestration

Refactor the current one-shot `App` lifecycle into a resident explicit-shutdown application without yet adding the production global hotkey or finished tray UI.

Deliverables:

- Separate final process termination from reusable capture-session completion.
- Introduce the dispatcher-owned application/session state model.
- Create overlays on demand rather than at startup.
- Return to idle after success, every cancellation path, and recoverable session cleanup.
- Ignore concurrent/repeated capture requests outside idle.
- Preserve all selection, monitor, DPI, JSON, and clipboard contracts.
- Convert `Alt+F4` and unexpected overlay closure to capture cancellation.
- Retain the existing per-session mutex and final `ApplicationTerminationGate` role.
- Add focused unit tests for state transitions, exactly-one admission, repeated cycles, and non-terminating outcomes.
- Provide a temporary internal invocation path only if needed to exercise repeated sessions before Phase 2/3; remove or constrain it before final delivery.

Phase gate:

- Multiple success/cancellation sessions can run in one process under automated or controlled invocation.
- No capture outcome terminates the owner process.
- Full Debug/Release unit suite passes with zero warnings/errors.

Phase 1 implementation notes (2026-06-15):

- Added `ApplicationSessionState` and dispatcher-owned `CaptureSessionCoordinator` with explicit `Starting`, `Idle`, `Capturing`, `ReportingError`, and `Exiting` states. Only `Idle` admits a request; busy requests are discarded and cleanup completes before the transition back to `Idle`.
- Refactored `App` so each accepted request resolves the pointer monitor and creates a fresh `SelectionWindow`. Success and ordinary cancellation close only that window and do not select a process exit code, shut down WPF, close Serilog, or release the per-session mutex. `ApplicationTerminationGate` remains reserved for duplicate-instance and fatal final shutdown.
- Normalized `Alt+F4` and unexpected window closure into capture cancellation. App-owned cleanup detaches terminal event handlers before closing the overlay, preventing stale subscriptions and duplicate terminal work.
- Added focused coordinator and window contract tests covering dispatcher ownership, exact-one admission, no queueing while busy, four sequential sessions, non-terminating completion, cleanup-before-idle, failed-cleanup busy state, error-report busy state, final exit idempotence, unexpected-close cancellation, and silent app-owned close. Existing `ApplicationTerminationGate` concurrency/idempotence coverage remains unchanged.
- Retained a single startup-dispatched capture request as the tightly constrained temporary Phase 1 invocation path. It is not a public compatibility contract and is explicitly removed in Phase 2 when the production hidden-window/hotkey surface is introduced.
- Deliberately deferred all Phase 2+ work: native hotkey/message-window infrastructure, tray UI and icon, notifications, Explorer recovery, broad recoverable-error policy conversion, desktop-suite conversion, publishing changes, and final documentation overhaul.
- Verification commands run sequentially from `screencaphelper`: restore succeeded; Debug and Release solution builds each completed with 0 warnings and 0 errors; focused Debug and Release unit runs each passed 70, failed 0, skipped 0.
- The prescribed solution-level Debug and Release test commands also discovered `ScreenCapHelper.DesktopTests`. In this restricted session, desktop initialization failed before application launch because `GetCursorPos` returned access denied; each run reported 54 failed, 0 passed, and 4 skipped. No desktop-global input, clipboard, or runtime assertion executed. The existing suite also encodes the superseded one-shot exit contract and remains scheduled for Phase 5 conversion.
- Runtime/manual evidence is limited to behavioral unit coverage in this session. Residual risk is native WPF integration for repeated real capture cycles, focus transitions, and `Alt+F4` on an unlocked interactive desktop; those checks must be performed where exclusive desktop input is available.
- User approved Phase 1 on 2026-06-15. Implementation commit: `d57c1aa` (`Add reusable ScreenCapHelper capture lifecycle`).

## Phase 2: Hidden Message Window And Global Hotkey

Add the resident native control surface and fixed hotkey behavior.

Deliverables:

- Hidden message-only/control window with no taskbar or `Alt+Tab` presence.
- `RegisterHotKey`/`UnregisterHotKey` interop for `Ctrl+Alt+P`, `VK_P`, and `MOD_NOREPEAT`.
- Keep registration for the process lifetime; ignore `WM_HOTKEY` while busy.
- Explicit retry API with no periodic retry or polling.
- Fresh-press startup behavior and dispatcher serialization.
- Normal session-ending integration and hidden-window cleanup.
- Unit tests around message dispatch, registration outcomes, retry state, duplicate messages, and shutdown behavior using testable native abstractions.

Phase gate:

- Hotkey activation repeatedly starts capture from idle and never queues while busy.
- Registration failure is represented as recoverable state even before tray presentation is completed.
- Full Debug/Release unit suite passes with zero warnings/errors.

Phase 2 implementation notes (2026-06-15):

- Added a zero-size hidden top-level `HwndSource` control window with tool-window and no-activate extended styles. It has no visible/taskbar/`Alt+Tab` presence while remaining eligible for session and future shell broadcast messages such as Phase 3 `TaskbarCreated` recovery.
- Added testable `RegisterHotKey`/`UnregisterHotKey` interop and `GlobalHotKeyService` for the exact fixed shortcut: `MOD_CONTROL | MOD_ALT | MOD_NOREPEAT` with `VK_P`. Registration ownership lasts until final process cleanup.
- Added independent hotkey availability state. Initial registration failure leaves startup usable and idle, records the Win32 error, performs no polling or automatic retry, and supports one explicit retry API for the later tray command.
- Added `NativeControlMessageController` handling for `WM_HOTKEY`, `WM_QUERYENDSESSION`, and `WM_ENDSESSION`. Hotkey identity, registration ownership, and idle availability are checked before dispatcher posting; `RequestCapture` rechecks the reusable coordinator on the dispatcher so simultaneous queued messages still admit exactly one session and never queue a replacement.
- Removed the temporary Phase 1 startup-dispatched capture. Normal startup now creates no overlay and waits for a fresh post-registration hotkey message.
- Added normal Windows session-ending handling with final exit code `0`. Final cleanup unregisters the hotkey and disposes the hidden window idempotently; unregister failure is logged and does not block shutdown.
- Added focused unit coverage for exact constants/native arguments, recoverable registration failure, explicit retry, duplicate registration suppression, unregister/disposal idempotence, pre-registration/startup/busy message rejection, dispatcher serialization, duplicate-message admission, session-ending messages, and hidden-window shell styles/hook cleanup.
- Updated `App.xaml.cs`, `NativeMethods.cs`, `README.md`, and historical `PLAN.md`; added four interop files, three lifecycle files, and three focused test files. No desktop-test files, root solution/project files, publishing files, or unrelated paths were changed.
- Verification ran sequentially from `screencaphelper`: restore succeeded; Debug and Release solution builds each completed with 0 warnings and 0 errors; focused Debug and Release unit runs each passed 86, failed 0, skipped 0; `git diff --check` passed. The desktop suite was intentionally not run under the intermediate-phase policy.
- Deliberately deferred Phase 3+ work: tray icon/UI/menu, tooltip and balloons, retry presentation, `TaskbarCreated` registration/recovery, broad recoverable error conversion, normal tray `Exit`, desktop-suite conversion, publishing, and final documentation.
- Residual risk is real interactive Windows behavior for hotkey ownership/conflicts, shell visibility, shortcut-held-during-startup behavior, repeated native activation, and sign-out delivery. These paths are abstraction-tested but were not driven on an unlocked desktop in this session.
- User approved Phase 2 on 2026-06-15. Implementation commit: `19e6e8f` (`Add ScreenCapHelper global hotkey control`).

## Phase 3: Tray UI, Icon, Notifications, And Explorer Recovery

Add the complete user-facing resident tray experience.

Deliverables:

- Enable WinForms support and implement `NotifyIcon`/`ContextMenuStrip` without third-party packages.
- Embed the multi-size black-square icon with thin white outline as app and tray icon.
- Stable menu: `Capture`, `Retry Hotkey`, separator, `Exit`.
- `Capture` shortcut text, command enablement, and post-menu-close dispatch.
- Left-click/double-click no-op behavior.
- Normal/failure tooltips and hotkey failure/retry balloons.
- No blocking fallback when informational notifications are suppressed.
- `TaskbarCreated` registration and tray icon restoration after Explorer restart.
- Tray infrastructure is created before the initial hotkey attempt; capture remains disabled until startup completes.
- Focus-loss cancellation behavior when the tray menu is opened during capture.
- Unit tests for menu state, tooltip state, notifications, no-op activation, and shell restart handling.

Phase gate:

- Manual tray checks confirm icon readability in light and dark taskbar modes, stable menu behavior, no left/double-click action, hotkey failure/retry state, and Explorer-recovery logic where safely testable.
- Full Debug/Release unit suite passes with zero warnings/errors.

Phase 3 implementation notes (2026-06-15):

- Enabled built-in WinForms support and added a process-owned `NotifyIcon`/`ContextMenuStrip` tray service with the stable `Capture`, `Retry Hotkey`, separator, and `Exit` layout. `Capture` displays `Ctrl+Alt+P`; retry remains visible and is enabled only while registration is unavailable.
- Added a dedicated embedded application/tray icon containing PNG-backed `16`, `20`, `24`, `32`, `40`, `48`, and `256` pixel frames. The design is a black square with a thin white outline; the 256-pixel frame was visually inspected and the ICO directory/frame dimensions were validated.
- Tray infrastructure is created before the first hotkey registration attempt. Capture remains disabled through startup, becomes available only while idle, and is disabled during capture. Tray `Exit` remains wired while busy, with the complete shutdown policy deliberately left for Phase 4.
- Tray `Capture` is deferred until the context menu `Closed` event. Hotkey messages are also rejected while the menu is open. Opening the menu during capture therefore permits the existing focus-loss cancellation to finish before any menu capture command can execute.
- Added healthy and unavailable tooltip states, one non-blocking initial hotkey-failure balloon, explicit retry failure presentation, and the required retry-success balloon. Informational notifications have no dialog fallback.
- Registered the broadcast `TaskbarCreated` message and routed it through the hidden top-level native control window to restore `NotifyIcon` visibility without restarting Explorer in tests.
- Added focused tray abstractions/controllers and unit coverage for startup/busy/idle menu states, stable labels, deferred capture dispatch, retry success/failure, tooltip/notification state, left/double-click no-op policy, shell-message registration, `TaskbarCreated` dispatch, tray restoration, and disposal. The concrete tray view now explicitly disposes its cloned icon with the notification resources.
- Updated `App.xaml.cs`, project WinForms/icon settings, native/shell message integration, `README.md`, and historical `PLAN.md`; added the icon, tray service files, shell registration files, and focused tests. Desktop tests and unrelated repository paths were untouched.
- Verification ran sequentially from `screencaphelper`: restore succeeded; Debug and Release builds each completed with 0 warnings and 0 errors; focused Debug and Release unit runs each passed 102, failed 0, skipped 0; `git diff --check` passed. Desktop tests were intentionally not run.
- Manual evidence in this session was limited to static icon inspection and unit-level shell/menu behavior. Residual interactive checks are taskbar readability in light/dark modes, notification suppression, controlled hotkey conflict/retry, real menu focus-loss cancellation, and Explorer recreation; Explorer was not restarted.
- Deliberately deferred Phase 4+ work: recoverable monitor/capture-start and clipboard policy, app-owned blocking-dialog busy state, complete tray `Exit` cleanup, desktop-suite conversion, publishing, and final documentation.
- User approved Phase 3 on 2026-06-15. Implementation commit: `96318f5` (`Add ScreenCapHelper tray interface`).

## Phase 4: Recoverable Errors And Final Shutdown

Complete resident-process error policy and cleanup.

Deliverables:

- Monitor/capture-start failures become logged tray balloons and return to idle.
- Clipboard exhaustion keeps the existing one-dialog JSON contract without ending the process.
- Blocking app-owned error UI creates a busy state that rejects captures but permits `Exit`.
- `Exit` cancels active capture, closes owned dialogs where possible, unregisters hotkey, removes tray icon, disposes message infrastructure, flushes logging, releases mutex, and exits `0` without confirmation.
- Session ending follows normal cleanup and exits `0`.
- Duplicate instance remains silent exit `2`.
- Fatal startup/unhandled failures report once and exit `3`.
- Unregister/cleanup failures are logged and do not obstruct final process termination.
- Logs rotate once at startup and contain all capture sessions and final shutdown.

Phase gate:

- Controlled runtime probes cover success, all cancellations, recoverable capture-start failure, clipboard exhaustion, hotkey registration failure/retry, duplicate launch, normal exit, session shutdown where feasible, and fatal startup handling.
- Full Debug/Release unit suite passes with zero warnings/errors.

Phase 4 implementation notes (2026-06-15):

- Converted monitor discovery and overlay startup failures into recoverable capture outcomes. Failures are logged, request one non-blocking tray balloon, clean overlay and cancellation state, and return to idle without selecting a process exit code.
- Added a closeable app-owned WPF error dialog for exhausted clipboard retries. The dialog retains the uncopied JSON, keeps the application in `ReportingError`, rejects capture requests while open, preserves the prior clipboard, and returns to idle only after reporting and cleanup complete.
- Added cancellation-aware clipboard completion and terminal-event claiming so duplicate completion/cancellation events, shutdown during retry, and shutdown during error reporting cannot restore idle or admit another capture after `Exiting` begins.
- Added an ordered idempotent final-cleanup coordinator. Tray `Exit` and Windows session ending enter `Exiting`, cancel active capture work, close app-owned UI where possible, clean the overlay, remove exception handlers, unregister the hotkey, dispose the tray and hidden message window, flush logging, release the mutex, and exit `0` without confirmation.
- Cleanup failures are best effort and independently reported through Serilog and debugger output where available. Hotkey, tray, message-window, dialog, overlay, logging, mutex, and WPF shutdown failures do not obstruct later cleanup or the selected final exit code.
- Preserved silent duplicate exit `2` and fatal startup/unhandled exit `3`; added a shared tested exit-code contract. Logging still rotates once at process startup and remains open across recoverable capture sessions.
- Added focused unit coverage for recoverable start failure, one-dialog clipboard reporting lifecycle, busy rejection, Exit from idle/capturing/reporting-error, shutdown races, double terminal events, cleanup ordering/idempotence/failure continuation, tray notification, and stable final exit codes.
- Updated `App.xaml.cs`, capture/tray lifecycle controllers, `README.md`, and historical `PLAN.md`; added exit-code, recoverable-error, closeable-dialog, and final-cleanup components plus focused tests. No desktop-test files, root solution/project files, publishing files, or unrelated paths were changed.
- Verification ran sequentially from `screencaphelper`: restore succeeded; Debug and Release builds each completed with 0 warnings and 0 errors; focused Debug and Release unit runs each passed 114, failed 0, skipped 0; `git diff --check` passed.
- Runtime/manual evidence was limited to deterministic unit-level lifecycle, cleanup, and race coverage because desktop-global automation is explicitly deferred. The existing Phase 3 interactive evidence still covers tray presentation and unchanged monitor/selection behavior.
- Deliberately deferred Phase 5+ work: conversion or execution of `ScreenCapHelper.DesktopTests`, Windows UI Automation of the real tray menu, repeated resident-process desktop workflows, publishing, and final documentation overhaul.
- Residual risk is real Windows behavior while closing the app-owned modal dialog, session-ending delivery during native/clipboard activity, notification suppression, and cleanup failures in concrete Win32/WinForms/WPF resources. These paths have testable-controller coverage but were not driven with desktop-global automation in Phase 4.
- User approved Phase 4 on 2026-06-15. The resulting implementation commit hash is reported in the session record because a commit cannot contain its own hash.

## Phase 5: Unit And Desktop Integration Test Conversion

Convert the existing process-exit-oriented desktop suite to the resident tray contract and broaden reusable-session coverage.

Deliverables:

- Launch one Release process and exercise several success/cancellation cycles while asserting it stays alive between cycles.
- Trigger capture through the real global hotkey and tray `Capture` command.
- Invoke normal final shutdown through the actual tray context menu using Windows UI Automation.
- Keep any test-only shutdown mechanism limited to fixture cleanup after failures.
- Verify `Capture` disablement/busy behavior, hotkey `MOD_NOREPEAT`, simultaneous request rejection, and return to idle after complete cleanup.
- Verify hotkey registration failure, explicit retry where controllable, tooltip/menu state, and manual tray capture fallback.
- Preserve exact coordinate, DPI, JSON, clipboard, retry, cancellation, dialog, logging, mutex, no-console, and cleanup coverage.
- Do not restart Explorer in desktop tests; cover `TaskbarCreated` through unit tests.
- Update test infrastructure so teardown never kills unrelated processes and restores pointer, clipboard, focus, and test-owned resources.

Phase gate:

- Release build and unit suite pass.
- Desktop integration suite passes in an unlocked exclusive interactive session, with hardware-dependent capabilities reported as explicit skips.
- At least one test proves multiple captures and final tray exit in a single process.

Phase 5 implementation notes (2026-06-15):

- Converted the desktop harness from launch-immediately-capture to resident startup. Capture helpers now drive the real fixed `Ctrl+Alt+P` hotkey or invoke tray `Capture`, wait for overlay cleanup without process termination, and shut down successful fixtures through tray `Exit`.
- Added Windows UI Automation notification-area discovery and menu invocation for `Capture` and `Exit`. Added one lifecycle test that performs hotkey success, tray cancellation, another hotkey success, and final tray exit in one Release process while asserting liveness and clipboard state between cycles.
- Updated success, cancellation, clipboard contention, mutex reacquisition, logging, monitor, DPI, geometry, JSON, no-console, and startup-failure workflows for final resident exit code `0`; duplicate and fatal startup assertions remain `2` and `3`.
- Fixture cleanup now retains only test-launched process objects and can force-terminate only those PIDs after a failed fixture. It no longer enumerates or kills every process named `ScreenCapHelper`; pointer and foreground restoration occur only after initialization captured them.
- Required restore passed after scoped permission was granted for the sandbox-denied user NuGet configuration. Release solution build passed with 0 warnings and 0 errors; the focused Release unit suite passed 114, failed 0, skipped 0; `git diff --check` passed.
- The desktop run could not reach application launch in this restricted host because `GetPhysicalCursorPos` returned Win32 access denied during fixture initialization. The attempted run reported the existing hardware capability skips, but its remaining cases were environment failures rather than product assertions. Both required unlocked-exclusive desktop runs therefore remain pending and no pass count is claimed.
- No Explorer restart, publishing, Phase 6 work, staging, commit, or changes to the pre-existing `.idea` and `runtime-deps` paths were performed.
- User approved Phase 5 and requested its commit on 2026-06-15. The resulting implementation commit hash is reported in the session record because a commit cannot contain its own hash.

## Phase 6: Publishing, Documentation, And Final Validation

Finalize the portable resident application and replace obsolete one-shot documentation.

Deliverables:

- Confirm `publish.ps1` still produces the required self-contained `win-x64` deployment and includes the embedded icon plus adjacent configuration/native files.
- Update `README.md` to describe resident startup, fixed hotkey, tray commands, hotkey failure/retry, error behavior, shutdown, logging, deployment, and troubleshooting.
- Update the existing `PLAN.md` so historical one-shot implementation facts are clearly separated from the superseding tray contract, or archive/supersede sections without losing implementation history.
- Update desktop integration documentation and CI guidance for the long-lived tray suite and UI Automation requirements.
- Remove obsolete Windows-shortcut-key instructions and one-shot exit-code claims from active user guidance.
- Run complete Debug/Release verification, desktop integration tests, publish from the script directory and another working directory, artifact inspection, and final manual smoke checks.
- Verify no root solution/project integration and no unrelated repository churn.

Phase gate:

- Published app starts silently into the tray, supports repeated hotkey and tray captures, survives cancellation/recoverable errors, restores tray presence after shell recreation logic, and exits cleanly through `Exit`.
- Documentation matches actual behavior.
- All automated checks pass with zero warnings/errors; residual hardware checks are recorded precisely.

## Final Acceptance Criteria

The tray conversion is complete only when:

1. Normal launch shows only the tray icon and owns the fixed `Ctrl+Alt+P` hotkey when available.
2. `Ctrl+Alt+P` and tray `Capture` each start the existing monitor-under-pointer selection workflow.
3. Exactly one capture session can exist; requests while busy or while the tray menu is open are ignored.
4. Success writes the exact existing compact JSON and returns silently to idle without terminating the process.
5. Every agreed cancellation path preserves the clipboard and returns to idle without terminating the process.
6. Recoverable monitor/startup/clipboard failures are reported through their agreed UI and permit later fresh capture sessions.
7. Hotkey registration failure leaves tray capture usable and explicit retry works with the agreed state and notifications.
8. The tray menu, tooltip, icon, no-op clicks, busy enablement, and Explorer-recovery behavior match this plan.
9. The idle application has no main window, taskbar button, console, or `Alt+Tab` entry.
10. Tray `Exit` and Windows session shutdown clean up resources and exit `0`; duplicate launch exits `2`; fatal process failure exits `3`.
11. Existing coordinate, monitor, DPI, overlay, serialization, clipboard, logging, and per-session mutex contracts remain valid.
12. Unit and desktop tests prove repeated captures in one process and final shutdown through the real tray UI.
13. The self-contained `win-x64` publication and all active documentation describe and deliver the resident tray application.

## Orchestrator Session Bootstrap

The new work-orchestrator agent should begin by:

1. Reading this file in full.
2. Reading the current `README.md`, `PLAN.md`, `DESKTOP-INTEGRATION-TEST-PLAN.md`, and relevant source/tests.
3. Inspecting `git status`, branch, and recent commits without altering unrelated changes.
4. Confirming Phase 1 is the only assigned phase.
5. Creating a phase-specific worker handoff that repeats constraints and verification requirements but points back to this document as source of truth.
6. Reviewing the worker's diff and evidence before presenting Phase 1 for user approval.

The orchestrator must not assign Phase 2 until Phase 1 has passed its gate and the user has explicitly approved proceeding.
