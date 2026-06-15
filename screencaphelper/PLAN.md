# ScreenCapHelper Original One-Shot Plan

> Historical baseline: this document records the completed launch-and-exit implementation. `TRAY-APP-PLAN.md` is now the source of truth for the resident tray conversion. Tray Phases 1 through 4 supersede the one-shot lifecycle with reusable capture sessions, hidden hotkey/message infrastructure, tray presentation and shell recovery, recoverable capture/clipboard failures, app-owned error-dialog busy state, and ordered idempotent final shutdown. Desktop-suite conversion remains Phase 5 work.

## Purpose

Build a small, isolated Windows desktop utility that lets the user select a rectangular screen region and copies its monitor-local physical-pixel coordinates to the clipboard as compact JSON.

The original utility was launch-and-exit. The current Phase 4 implementation starts resident with only a tray icon, accepts fixed `Ctrl+Alt+P` or tray `Capture`, and returns to idle after capture success, cancellation, recoverable capture-start failure, or completed clipboard-error reporting. Tray `Exit` and Windows session ending perform final cleanup and exit `0`; duplicate startup remains silent `2`; fatal startup or unhandled failure exits `3`.

## Scope

### Included

- WPF application written in C# and targeting `net9.0-windows`.
- Immediate capture mode on launch, with no main window or system tray icon.
- Selection on the monitor containing the mouse pointer at launch.
- Visual dimming overlay and drag feedback.
- Monitor-local physical-pixel coordinates.
- Clipboard JSON output.
- Cancellation and failure handling.
- Single-instance enforcement.
- Debug-level Serilog logging beside the executable.
- Isolated solution, tests, documentation, and publish script under `screencaphelper`.
- Self-contained, single-file `win-x64` executable plus `appsettings.json`.

### Excluded

- Capturing or copying image pixels.
- A resident tray application or application-managed global hotkey.
- Cross-monitor selections.
- Frozen screenshot backgrounds.
- Magnification, keyboard adjustment, or other precision tools.
- ARM64 or x86 publishing.
- An explicit minimum Windows-version check.
- Integration with `MHookGpuScreenCap.sln` or its projects.
- Automated desktop input tests are deferred to Phase 11 and require a dedicated interactive Windows CI runner. They remain excluded from the fast unit-test project.

## Repository Layout

Create an independent solution inside `screencaphelper`:

```text
screencaphelper/
  ScreenCapHelper.sln
  PLAN.md
  README.md
  publish.ps1
  src/
    ScreenCapHelper/
      ScreenCapHelper.csproj
      App.xaml
      App.xaml.cs
      app.manifest
      appsettings.json
      ...
  tests/
    ScreenCapHelper.Tests/
      ScreenCapHelper.Tests.csproj
      ...
  publish/                 # generated and ignored
```

The helper solution must not be added to `MHookGpuScreenCap.sln` and must not reference existing repository projects.

## Decision Log

This section records the complete planning interview. Answers are normalized for clarity without changing the agreed decisions.

1. **Which UI framework should the helper use?**
   **Answer:** WPF.

2. **Should it be an always-running tray application or a launch-and-exit tool?**
   **Answer:** Launch and exit.

3. **Should capture begin immediately or after showing a small window?**
   **Answer:** Begin immediately on launch.

4. **Should a selection cross monitor boundaries or remain on one monitor?**
   **Answer:** Remain on one monitor.

5. **Should coordinates be monitor-local or virtual-desktop coordinates?**
   **Answer:** Monitor-local coordinates.

6. **Should the clipboard JSON contain only the rectangle or also monitor metadata?**
   **Answer:** Only `x`, `y`, `width`, and `height`.

7. **Should a drag from `(100, 100)` to `(200, 200)` produce width `100` and height `100`?**
   **Answer:** Yes.

8. **Should capture use a visual overlay or leave the screen unchanged except for a border?**
   **Answer:** Use a visual overlay.

9. **Should `Esc`, right-click, a zero-area selection, and focus loss cancel without changing the clipboard?**
   **Answer:** Yes.

10. **Should dragging in any direction be supported and normalized?**
    **Answer:** Yes.

11. **Should the active monitor be the one under the mouse pointer at launch?**
    **Answer:** Yes.

12. **Should the app show a copied confirmation or exit immediately after success?**
    **Answer:** Exit immediately.

13. **Should clipboard writes retry briefly and show the JSON in an error dialog if retries are exhausted?**
    **Answer:** Yes.

14. **Which deployment architecture and mode should be used?**
    **Answer:** Windows x64, self-contained.

15. **Should the overlay show the live desktop or a frozen screenshot?**
    **Answer:** Show the live desktop.

16. **Are crosshair and live coordinates sufficient, without magnification or keyboard nudging?**
    **Answer:** Yes; keep the scope small.

17. **Should every nonzero rectangle, including `1 x 1`, be accepted?**
    **Answer:** Yes.

18. **Should cancellation or failure preserve the existing clipboard?**
    **Answer:** Yes.

19. **Should the helper remain fully isolated with its own solution and no references to existing projects?**
    **Answer:** Yes.

20. **Should diagnostics be omitted or written to a file?**
    **Answer:** Write a log file next to the executable using the same configuration pattern as the repository.

21. **Should default logging be Debug or warnings/errors only?**
    **Answer:** Debug.

22. **Should only one active capture process be allowed?**
    **Answer:** Yes.

23. **Should clipboard text use lowercase compact JSON with no whitespace or trailing newline?**
    **Answer:** Yes.

24. **Should output use physical pixels under Per-Monitor DPI Aware V2?**
    **Answer:** Yes.

25. **Should `Esc` cancel while all other keyboard input is ignored?**
    **Answer:** Yes.

26. **Should left-drag select, right-click cancel, and other mouse buttons do nothing?**
    **Answer:** Yes.

27. **Should the overlay be topmost and cancel if focus is stolen, without blocking system shortcuts?**
    **Answer:** Yes.

28. **Is a two-file deployment containing `ScreenCapHelper.exe` and `appsettings.json` acceptable?**
   **Answer:** Yes as the intended managed application layout. Phase 9 validation established that .NET 9 WPF also requires five native support DLLs beside those files.

29. **Should failure to write logs beside the executable be nonfatal?**
    **Answer:** Yes.

30. **Should deterministic logic receive unit tests while desktop interaction remains a manual smoke test?**
   **Answer:** Initially yes. Phase 10 validation demonstrated enough repeatable desktop behavior to justify a separate C# desktop-integration suite in Phase 11; genuinely visual and unavailable-hardware checks remain manual.

31. **Should the isolated solution contain `ScreenCapHelper` and `ScreenCapHelper.Tests`?**
    **Answer:** Yes.

32. **Should `publish.ps1` create a Release, self-contained, single-file `win-x64` build under `screencaphelper/publish`?**
    **Answer:** Yes.

33. **Should generated publish output and local logs be ignored by Git?**
    **Answer:** Yes.

34. **Should the cyan border be drawn outside the selected pixel area where possible?**
    **Answer:** Yes.

35. **Should an endpoint leaving the active monitor be clamped without physically confining the cursor?**
    **Answer:** Yes.

36. **Should left-button down begin selection, capture the mouse, and cancel if capture is lost?**
    **Answer:** Yes.

37. **Should the app enforce Windows 11 22H2 or later as a minimum version?**
    **Answer:** No explicit Windows-version requirement. Target `net9.0-windows`, test on Windows 11, and do not intentionally block Windows 10.

38. **Should exit codes be `0` success, `1` cancellation, `2` second instance, and `3` failure?**
    **Answer:** Yes.

39. **What should the live coordinate label display?**
    **Answer:** Only compact `x`, `y`, `h`, and `w` values, for example `x:120 y:80 h:480 w:640`.

40. **Should the dimming overlay use approximately 35% black opacity?**
    **Answer:** Yes.

41. **Should the selection border be a two-pixel bright cyan border?**
    **Answer:** Yes.

42. **Should planning end with a plan document or proceed directly into implementation?**
    **Answer:** Create the plan document before implementation.

## User Workflow

1. The user launches `ScreenCapHelper.exe`, commonly through a Windows shortcut with an externally configured shortcut key.
2. The process acquires a single-instance lock. If another capture is active, it logs the condition and exits with code `2`.
3. The application determines which monitor currently contains the mouse pointer.
4. A topmost overlay immediately covers and dims only that monitor.
5. The user holds the left mouse button and drags in any direction.
6. During the drag, the application shows a live border and a compact label in this form:

   ```text
   x:120 y:80 h:480 w:640
   ```

7. Releasing the left mouse button normalizes the rectangle, writes compact JSON to the clipboard, and exits immediately.

No success notification is shown after the clipboard write.

## Coordinate Contract

- Coordinates and dimensions are physical screen pixels, not WPF device-independent units.
- The process declares Per-Monitor DPI Aware V2 in its application manifest.
- The selected monitor's physical top-left pixel is `(0, 0)`.
- The JSON never contains virtual-desktop coordinates or negative coordinates.
- Selection uses half-open bounds: the starting edge is inclusive and the ending edge is exclusive.
- A drag from `(100, 100)` to `(200, 200)` produces width `100` and height `100`.
- Reverse-direction drags are normalized to top-left `x` and `y` with positive width and height.
- Any nonzero selection is valid, including `1 x 1`.
- A zero-width or zero-height selection is a cancellation and does not modify the clipboard.
- If the pointer leaves the active monitor while dragging, clamp the selection endpoint to the nearest monitor edge. Do not physically confine the cursor.

## Clipboard Contract

For a valid selection, place exactly this shape on the clipboard as plain text:

```json
{"x":120,"y":80,"width":640,"height":480}
```

Requirements:

- Lowercase property names.
- Property order: `x`, `y`, `width`, `height`.
- No indentation or other optional whitespace.
- No trailing newline.
- Serialize with `System.Text.Json`; do not construct JSON through string concatenation.
- Retry clipboard writes briefly because another Windows process can temporarily hold the clipboard.
- Keep clipboard retry timings in one testable policy rather than scattering delays through UI code.
- If all retries fail, show an error dialog containing the JSON, log the failure, and exit with code `3`.
- Cancellation and unrelated errors must leave the existing clipboard unchanged.

## Overlay Design

- Create a borderless, topmost WPF window covering exactly the active monitor.
- Activate and focus the overlay immediately.
- Use a black dimming layer at approximately 35% opacity.
- Use a crosshair cursor.
- Begin selection on left-button down and capture the mouse until release.
- Allow dragging in every direction.
- Render the selected area clear rather than dimmed.
- Draw a bright cyan, two-physical-pixel border outside the selected pixel area where monitor bounds permit.
- Place the live coordinate label outside the rectangle when space permits; move it inside when required to keep it visible.
- Ignore middle and extra mouse buttons.
- Right-click cancels.
- `Esc` cancels; all other keys are ignored.
- Losing activation, focus, or mouse capture unexpectedly cancels and exits so an overlay cannot remain stuck.
- Do not use exclusive fullscreen or interfere with Windows shortcuts such as `Alt+Tab`.
- Use the live desktop beneath the transparent overlay; do not take a screenshot.

The overlay's drawing math must account for monitor DPI so visual borders and labels align with physical-pixel selection bounds while WPF renders in device-independent units.

## Application Lifecycle

- Build with `OutputType` set to `WinExe`; no console window may flash during normal launch.
- The application has no conventional main window.
- Acquire a named mutex early enough to prevent two overlays appearing.
- Initialize logging on a best-effort basis.
- Install handlers for dispatcher and process-level unhandled exceptions.
- Resolve the pointer monitor and display the overlay.
- Flush and close Serilog during all graceful exits and best-effort exception cleanup.

Exit codes:

| Code | Meaning |
| ---: | --- |
| `0` | Valid selection copied successfully |
| `1` | User cancellation or invalid zero-area selection |
| `2` | Another helper instance is active |
| `3` | Clipboard failure or unexpected application failure |

## Logging

Follow the Serilog configuration/bootstrap pattern already used by the repository's WPF test host, adjusted so logs are beside the helper executable.

- Load Serilog settings from `appsettings.json` with reload disabled.
- Default minimum level is `Debug`; override `Microsoft` and `System` to `Warning`.
- Use the file sink with a one-second flush interval.
- Enrich with log context, machine name, and thread ID.
- Resolve the active log path from `AppContext.BaseDirectory`:

  ```text
  log-latest.txt
  ```

- At startup, rotate an existing active log to:

  ```text
  log-latest.YYYYMMDD-HHMMSS.old
  ```

- Add a numeric suffix if the archive name already exists.
- Log startup, selected monitor identity and physical bounds, DPI information, drag result, clipboard attempts, cancellation reason, single-instance rejection, shutdown, and exceptions.
- Do not log on every mouse-move event. Log the completed normalized rectangle once.
- A failure to create, rotate, configure, or write the log is nonfatal. Capture must continue without logging.
- Do not show a logging-error dialog.

Although the configuration can retain the repository's console sink for pattern consistency, `WinExe` means it is not a user-facing diagnostic channel. The file is authoritative.

## Architecture

Keep the implementation small, but separate OS interaction from deterministic logic:

- `App`: startup, mutex, exit codes, exception handling, and shutdown.
- `LogBootstrapper`: best-effort Serilog setup, path resolution, and rotation.
- `MonitorService`: cursor lookup, monitor selection, physical monitor bounds, and DPI data through Win32 APIs.
- `SelectionWindow`: WPF overlay, pointer/keyboard input, mouse capture, and rendering.
- `SelectionGeometry`: clamping, reverse-drag normalization, half-open bounds, and physical/DIP conversion.
- `SelectionResult`: immutable `x`, `y`, `width`, and `height` value.
- `SelectionJsonSerializer`: deterministic compact `System.Text.Json` output.
- `ClipboardWriter`: clipboard access and bounded retry policy.

Use direct P/Invoke only for capabilities WPF does not expose reliably, such as physical cursor/monitor discovery and DPI information. Keep declarations centralized and use Windows SDK types where practical.

## DPI and Monitor Implementation Notes

- Declare Per-Monitor DPI Aware V2 before creating any WPF windows, preferably through the manifest.
- Obtain the physical cursor position and select the nearest containing monitor with Win32 monitor APIs.
- Read the selected monitor's physical bounds.
- Position the WPF overlay using the monitor's desktop location converted to WPF units for that monitor.
- Convert pointer positions to physical coordinates before normalization and JSON generation.
- Do not infer physical pixels by assuming 96 DPI.
- Test mixed-DPI conversion as pure arithmetic where possible.
- Manually verify on monitors positioned left, right, above, and below the primary display, even though output remains monitor-local.

## Error Handling

- `Esc`, right-click, zero-area release, focus loss, and unexpected mouse-capture loss are cancellations with exit code `1`.
- If monitor discovery fails, show one concise error dialog, log when available, and exit with code `3`.
- If clipboard retries are exhausted, show one concise error dialog containing the JSON that could not be copied and exit with code `3`.
- Unexpected exceptions show a concise error dialog, log full exception details when available, and exit with code `3`.
- Avoid multiple dialogs for the same failure.
- Release mouse capture, close the overlay, release the mutex, and flush logging during cleanup.

## Testing

Use xUnit in `ScreenCapHelper.Tests`.

Automated unit tests must cover:

- Rectangle normalization in all four drag directions.
- Half-open edge semantics.
- Minimum `1 x 1` selection.
- Zero-width and zero-height rejection.
- Endpoint clamping to every monitor edge.
- Monitor-local coordinate conversion when the monitor has a nonzero or negative virtual-desktop origin.
- WPF unit to physical-pixel conversion at representative scale factors, including mixed X/Y values if supported by the conversion abstraction.
- Compact JSON property names, order, whitespace, and absence of a trailing newline.
- Clipboard retry policy: immediate success, transient failures followed by success, and exhausted retries.
- Log rotation archive naming and collision suffix behavior without requiring writes beside the test executable.

Do not automate actual global mouse input, focus stealing, or the Windows clipboard in the fast `ScreenCapHelper.Tests` unit project. Phase 11 places those process-level checks in the separate, serialized `ScreenCapHelper.DesktopTests` project described in `DESKTOP-INTEGRATION-TEST-PLAN.md`.

Manual smoke-test checklist:

1. Launch on each available monitor and confirm only the pointer monitor dims.
2. Test all four drag directions and compare the preview label with clipboard JSON.
3. Test `1 x 1`, monitor edges, and dragging outside each edge.
4. Test Windows scaling at 100%, 125%, 150%, and mixed-DPI monitors where available.
5. Confirm `Esc`, right-click, click-without-drag, `Alt+Tab`, and focus loss leave the clipboard unchanged.
6. Launch a second instance and confirm no second overlay appears and exit code `2` is returned.
7. Temporarily lock the clipboard and verify retries and final error behavior.
8. Run from a location where logs cannot be written and confirm capture still works.
9. Confirm `log-latest.txt` is created beside the executable when writable and rotates on the next run.
10. Confirm no console window or post-success notification appears.

## Dependencies

Use the repository's pinned Serilog package family and compatible .NET 9 configuration packages:

- `Serilog`
- `Serilog.Settings.Configuration`
- `Serilog.Sinks.File`
- `Serilog.Sinks.Console`
- `Serilog.Enrichers.Environment`
- `Serilog.Enrichers.Thread`
- `Microsoft.Extensions.Configuration.Json`

Use xUnit and the existing repository test package conventions for the test project. Pin every package version explicitly.

No screen-capture library is needed because the tool records geometry and does not capture pixels.

## Implementation Plan

### Implementation Workflow

Work proceeds one phase at a time. Every phase has a mandatory completion gate copied from the main project's implementation workflow:

1. Implement only the current phase. Do not pull work forward from later phases unless it is strictly required to make the current phase compile or test.
2. Restore and build the complete isolated `ScreenCapHelper.sln`, then run every test available at that point.
3. Fix all failures and warnings before presenting the phase for review. Warnings are errors. If an external or hardware prerequisite prevents verification, document the exact blocker, attempted command, and available evidence instead of treating the phase as complete.
4. Update the progress tracker, decisions, architecture, implementation details, and phase notes in this document so they describe the repository as actually built rather than the original intention.
5. Update `README.md` with any commands, prerequisites, deployment details, logging behavior, troubleshooting, limitations, or implementation-status changes introduced by the phase.
6. Present the completed changes and exact verification results to the user, including test totals and any manual checks or remaining blockers.
7. Ask whether the user is happy with the phase and whether they want to commit it.
8. Do not begin the next phase until the user explicitly approves proceeding. If a commit is requested, create and verify that commit before starting the next phase.

The standard automated verification sequence, once the solution exists, is:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
```

Run these commands from `screencaphelper`. Add Release build/test and phase-specific checks when the current phase changes publishing or runtime behavior. Do not rely on tests from the root `MHookGpuScreenCap.sln` to validate this isolated tool.

### Progress Tracker

Update this table at the end of each phase. A phase is `Complete` only after its completion gate has passed and the user has approved proceeding.

| Phase | Status | Verification | User approval |
| ---: | --- | --- | --- |
| 1. Scaffold isolated solution | Complete | Passed: restore; Debug/Release build and test | Approved 2026-06-14 |
| 2. Deterministic domain logic | Complete | Passed: 25 Debug/Release tests | Approved 2026-06-14 |
| 3. Native monitor and DPI interop | Complete | Passed: 30 tests; two-monitor manual probe | Approved 2026-06-14 |
| 4. Best-effort logging | Complete | Passed: 34 tests; rotation and no-write probes | Approved 2026-06-14 |
| 5. Overlay window | Complete | Passed: 36 tests; 100%/150% visual checks | Approved 2026-06-14 |
| 6. Input and cancellation state machine | Complete | Passed: 53 tests; two-monitor input/cancellation smoke suite | Approved 2026-06-14 |
| 7. Clipboard output | Complete | Passed: 58 tests; clipboard success, retry, exhaustion, and cancellation smoke checks | Approved 2026-06-14 |
| 8. Application lifecycle and exit codes | Complete | Passed: 61 tests; all exit codes and lifecycle smoke checks | Approved 2026-06-14 |
| 9. Publish and Git hygiene | Complete | Passed: Debug/Release builds and 61 tests; guarded win-x64 self-contained publish and cancellation smoke | Approved 2026-06-14 |
| 10. Documentation and final validation | Complete | Passed: Release build, 61 tests, publish, two-monitor desktop checks, artifact and scope review | Approved 2026-06-14 |
| 11. Automated desktop integration tests | Complete | Release build and 61 unit tests passed; desktop suite passed twice with 25 passed and 4 capability skips per run | Approved 2026-06-15 |

Allowed status values are `Not started`, `In progress`, `Blocked`, `Awaiting approval`, and `Complete`.

### Phase Notes Convention

After implementing a phase, add a `Phase N Implementation Notes` subsection immediately after that phase. Record:

- The files and behavior actually added or changed.
- Material design decisions made during implementation.
- Any deliberate deferrals to later phases.
- Exact restore, build, test, publish, and manual-check commands run.
- Date, pass/fail counts, warning/error counts, and relevant runtime observations.
- External blockers and residual verification items.
- The commit hash when the user requests and approves a phase commit.

Do not rewrite planned work as though it has already happened. Keep planned steps in the phase body and factual completed work in its implementation notes.

Implementation should proceed in the following order.

### Phase 1: Scaffold the Isolated Solution

Create:

- `ScreenCapHelper.sln`
- `src/ScreenCapHelper/ScreenCapHelper.csproj`
- `tests/ScreenCapHelper.Tests/ScreenCapHelper.Tests.csproj`
- Initial WPF `App.xaml` and `App.xaml.cs`
- `README.md`

Project configuration:

- Target `net9.0-windows`.
- Set `UseWPF` to `true`, `OutputType` to `WinExe`, nullable reference types on, implicit usings on, and warnings as errors.
- Pin all package versions explicitly.
- Reference the application project from the test project.
- Keep both projects independent of the root solution and projects.

Verification gate:

- `dotnet restore` succeeds from `screencaphelper`.
- The isolated solution builds in Debug and Release.
- A placeholder test runs successfully.
- Update this document and `README.md`, present the phase results, and stop for user approval before Phase 2.

#### Phase 1 Implementation Notes

Implemented on 2026-06-14:

- Added the independent `ScreenCapHelper.sln` containing only `src/ScreenCapHelper/ScreenCapHelper.csproj` and `tests/ScreenCapHelper.Tests/ScreenCapHelper.Tests.csproj`.
- Added a minimal `net9.0-windows` WPF `WinExe` application with nullable reference types, implicit usings, and warnings as errors enabled. The placeholder application has no window or capture behavior; all functional behavior remains deferred to later phases.
- Added an xUnit project targeting `net9.0-windows`, referencing the application project, and pinning `Microsoft.NET.Test.Sdk` `17.12.0`, `xunit` `2.9.3`, and `xunit.runner.visualstudio` `2.8.2` to match repository conventions.
- Added one placeholder test proving that the test project is discovered and runnable.
- Added `README.md` with prerequisites, isolation constraints, current status, and build/test commands.
- Did not modify or integrate with `MHookGpuScreenCap.sln` or any existing project.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed for both projects.
- Debug build: passed with 0 warnings and 0 errors.
- Release build: passed with 0 warnings and 0 errors.
- Debug tests: 1 passed, 0 failed, 0 skipped.
- Release tests: 1 passed, 0 failed, 0 skipped.
- No manual UI checks apply because Phase 1 intentionally contains no user interface window or capture behavior.
- The first sandboxed restore attempt could not read the user-level NuGet configuration. Re-running the identical command with approved access succeeded; this is an execution-environment permission constraint, not a project failure.
- User approved Phase 1 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 2: Implement Deterministic Domain Logic

Add small UI-independent types:

- `SelectionPoint` or an equivalent integer physical-pixel point.
- `PhysicalBounds` for monitor bounds.
- `SelectionResult` for normalized monitor-local output.
- `SelectionGeometry` for endpoint clamping, monitor-origin subtraction, reverse-drag normalization, and zero-area rejection.
- `DpiTransform` for explicit physical-pixel and WPF-unit conversions.
- `SelectionJsonSerializer` using source-generated or explicitly configured `System.Text.Json` serialization.
- Clipboard retry options and a retry executor that accepts an injected write operation and delay abstraction.

Write unit tests before connecting this logic to WPF. Cover all cases listed in the Testing section, including exact JSON text comparison.

Verification gate:

- Domain tests pass without constructing a WPF window or touching the real clipboard.
- The serializer produces exactly `{"x":120,"y":80,"width":640,"height":480}` for the representative case.
- Run the complete solution test suite, update documentation and phase notes, and stop for user approval before Phase 3.

#### Phase 2 Implementation Notes

Implemented on 2026-06-14:

- Added UI-independent `SelectionPoint`, `PhysicalBounds`, and `SelectionResult` value types using integer physical-pixel coordinates.
- Added `SelectionGeometry` with endpoint clamping, four-direction normalization, monitor-origin subtraction, half-open endpoint semantics, full-edge selection support, and zero-area rejection.
- Added `DpiTransform` with independent X/Y DPI conversion. DIP-to-physical conversion uses explicit midpoint rounding away from zero.
- Added `SelectionJsonSerializer` using `System.Text.Json`. Serialization metadata on `SelectionResult` fixes lowercase property names and the required `x`, `y`, `width`, `height` order.
- Added `ClipboardRetryOptions`, `ClipboardRetryResult`, and `ClipboardRetryExecutor`. The executor accepts injected write, delay, and transient-exception classification delegates, so no WPF dispatcher or real clipboard is used in Phase 2 tests.
- Replaced the Phase 1 placeholder test with focused geometry, DPI, JSON, and retry-policy tests.
- Deliberately deferred Win32 monitor discovery, WPF rendering/input, and real clipboard access to their planned later phases.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed; both projects were up to date.
- Debug build: passed with 0 warnings and 0 errors.
- Release build: passed with 0 warnings and 0 errors.
- Debug tests: 25 passed, 0 failed, 0 skipped.
- Release tests: 25 passed, 0 failed, 0 skipped.
- Exact serializer assertion passed for `{"x":120,"y":80,"width":640,"height":480}` with no newline.
- Automated tests do not construct a WPF window, call Win32, or access the Windows clipboard.
- No manual UI checks apply to this deterministic phase.
- User approved Phase 2 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 3: Add Native Monitor and DPI Interop

Create a centralized native interop layer for:

- `GetCursorPos`
- `MonitorFromPoint`
- `GetMonitorInfo`
- Monitor DPI retrieval where required
- Any window-positioning interop needed after WPF creates the overlay handle

Create `MonitorService` to return one immutable model containing:

- Monitor device name or stable diagnostic identity
- Virtual-desktop physical bounds
- Width and height in physical pixels
- X and Y DPI or equivalent scale factors

Add `app.manifest` declaring Per-Monitor DPI Aware V2 and connect it through the project file. Keep Win32 structures and error handling inside the interop/service boundary.

Verification gate:

- The app can log the pointer monitor's physical bounds and DPI accurately.
- Manual inspection confirms correct values on the primary monitor and at least one non-primary or scaled monitor when available.
- Run all available automated tests, record manual hardware evidence, update documentation and phase notes, and stop for user approval before Phase 4.

#### Phase 3 Implementation Notes

Implemented on 2026-06-14:

- Added `app.manifest` with Per-Monitor DPI Aware V2 declarations and connected it through `ScreenCapHelper.csproj`.
- Added centralized native declarations for `GetCursorPos`, `MonitorFromPoint`, `GetMonitorInfo`, and `GetDpiForMonitor`, plus their Win32 structures and constants.
- Added `MonitorService` and immutable `MonitorSnapshot` to expose the pointer monitor's device name, virtual-desktop physical bounds, and independent X/Y DPI values.
- Added an internal native API boundary so monitor-result mapping and native failure handling can be tested without invoking Win32 in the unit suite.
- Added a temporary startup diagnostic in `App` that resolves the pointer monitor, writes its identity/bounds/DPI through `Debug.WriteLine`, and shuts down. Production logging, dialogs, exit-code orchestration, and overlay creation remain deferred to later phases.
- Added five unit tests covering monitor snapshot mapping, negative virtual origins, and cursor, handle, monitor-info, and DPI failure paths.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed; both projects were up to date.
- Debug build: passed with 0 warnings and 0 errors.
- Release build: passed with 0 warnings and 0 errors.
- Debug tests: 30 passed, 0 failed, 0 skipped.
- Release tests: 30 passed, 0 failed, 0 skipped.
- A temporary console probe under `C:\tmp` called the real `MonitorService`. The primary pointer monitor reported `\\.\DISPLAY1`, physical bounds `(0,0,3840,2160)`, and DPI `(144,144)`.
- The same probe briefly moved the pointer to the available left-side non-primary monitor and restored it in a `finally` block. It reported `\\.\DISPLAY2`, physical bounds `(-2560,0,2560,1440)`, and DPI `(96,96)`, confirming negative-origin and mixed-DPI behavior on the available hardware.
- The Release `ScreenCapHelper.exe` was launched directly; startup monitor discovery completed and the placeholder process exited with code `0`.
- Overlay placement and HWND-specific DPI behavior remain Phase 5 work because Phase 3 intentionally creates no window.
- User approved Phase 3 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 4: Implement Best-Effort Logging

Add `appsettings.json` and `LogBootstrapper` based on the repository test host pattern:

- Resolve `log-latest.txt` beside `ScreenCapHelper.exe`.
- Rotate an existing active log to a timestamped `.old` file.
- Add collision suffixes deterministically.
- Override the configured file path with the resolved absolute path.
- Configure Debug logging, enrichers, console sink, and file sink.
- Return a no-op/failure result rather than throwing when logging cannot initialize.

Extract archive-name selection into a testable function and add unit tests for no collision and repeated collision cases.

Verification gate:

- A normal launch creates `log-latest.txt` when the directory is writable.
- A second launch rotates the first log.
- The app still starts when its executable directory is not writable.
- Run the complete solution test suite, update documentation and phase notes, and stop for user approval before Phase 5.

#### Phase 4 Implementation Notes

Implemented on 2026-06-14:

- Added explicitly pinned `Microsoft.Extensions.Configuration.Json` and repository-matching Serilog packages for configuration, console/file sinks, machine-name enrichment, and thread enrichment.
- Added committed `appsettings.json`, copied to build output, with Debug default logging, `Microsoft`/`System` Warning overrides, console and one-second-flush file sinks, and the agreed enrichers.
- Added `LogBootstrapper` to resolve `log-latest.txt` from `AppContext.BaseDirectory`, rotate an existing active log, override the configured file path with the absolute runtime path, and return a structured failure instead of throwing when any logging step fails.
- Added deterministic `LogArchivePathSelector` collision handling and tests for the base timestamped name and repeated numeric suffixes.
- Added integration-level bootstrap tests using temporary directories for real file creation, message flushing, rotation, and missing-configuration failure behavior.
- Updated the Phase 3 startup diagnostic to log startup, selected monitor identity/bounds/DPI, monitor lookup failures, and shutdown. `Debug.WriteLine` remains as a nonessential diagnostic fallback when logging cannot initialize.
- Deliberately deferred production lifecycle exception handlers and idempotent shutdown orchestration to Phase 8.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed for both projects with the new pinned packages.
- The first Debug/Release build attempt failed with 7 missing `System.IO` symbol errors in the new logging files. Explicit `System.IO` imports were added; the complete build/test sequence was then rerun successfully.
- Final Debug build: passed with 0 warnings and 0 errors.
- Final Release build: passed with 0 warnings and 0 errors.
- Debug tests: 34 passed, 0 failed, 0 skipped.
- Release tests: 34 passed, 0 failed, 0 skipped.
- Two direct Release launches both exited `0`. The first created `log-latest.txt`; the second rotated it to `log-latest.20260614-141308.old` and created a new active log.
- The active log contained startup, `\\.\DISPLAY1` physical bounds `(0,0,3840,2160)`, DPI `(144,144)`, and shutdown entries.
- A clean Release build copy under `C:\tmp` was launched with write permission denied on its executable directory. It exited `0`; after restoring permission, the directory contained zero `log-latest*` files. The temporary directory was removed successfully.
- User approved Phase 4 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 5: Implement the Overlay Window

Create `SelectionWindow` as a borderless topmost WPF window with custom drawing. Prefer a single custom `FrameworkElement` or `DrawingVisual`-based surface over many repositioned controls so the four dimmed regions, border, and label update atomically.

Implement:

- Exact active-monitor placement.
- A transparent window with approximately 35% black dimming outside the selection.
- A clear selected region.
- Crosshair cursor.
- Cyan two-physical-pixel border positioned outside the selected region where bounds allow.
- Compact live label using `x`, `y`, `h`, and `w`.
- Label placement outside the rectangle with an inside fallback.
- WPF-unit rendering derived from physical-pixel state and current monitor DPI.

Do not implement clipboard or shutdown behavior yet. Raise explicit completed/cancelled events carrying the normalized result or cancellation reason.

Verification gate:

- Overlay covers only the pointer monitor.
- Overlay visuals align with physical pixels at 100% and at one scaled DPI setting.
- Rendering remains responsive during a fast drag and does not log mouse-move events.
- Run all available tests, record visual/manual evidence and untested monitor configurations, update documentation and phase notes, and stop for user approval before Phase 6.

#### Phase 5 Implementation Notes

Implemented on 2026-06-14:

- Added borderless, transparent, non-taskbar, topmost `SelectionWindow` with a crosshair cursor.
- Added physical `SetWindowPos` placement so the HWND covers exactly the selected monitor, including negative virtual-desktop origins.
- Added one custom `FrameworkElement` renderer that atomically draws four approximately 35% black dim regions, a clear selection interior, a bright cyan two-physical-pixel outside border, and the compact `x`, `y`, `h`, `w` label.
- Rendering converts physical selection coordinates independently through the monitor's X/Y DPI transform. The label is placed above the rectangle when possible, below otherwise, and inside as a final bounds-preserving fallback.
- Added explicit `SelectionCompleted` and `SelectionCancelled` event contracts carrying the normalized result or cancellation reason. Phase 5 does not connect mouse, keyboard, clipboard, or completion shutdown behavior.
- Added a temporary Phase 5 startup diagnostic that displays a centered half-monitor preview for two seconds and closes automatically. Phase 6 will replace this diagnostic with the real input state machine.
- Added STA unit tests for the completion and cancellation event contracts.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed; both projects were up to date.
- Initial Debug and Release builds passed with 0 warnings and 0 errors.
- The first test run found both new WPF contract tests executing on xUnit's MTA thread. The tests were moved to explicit STA threads; the full sequence then passed.
- Final Debug build: passed with 0 warnings and 0 errors.
- Final Release build: passed with 0 warnings and 0 errors.
- Final Debug tests: 36 passed, 0 failed, 0 skipped.
- Final Release tests: 36 passed, 0 failed, 0 skipped.
- A temporary Per-Monitor V2 capture helper under `C:\tmp` captured the primary `\\.\DISPLAY1` overlay at physical `3840 x 2160` and 150% scaling. The overlay covered only that monitor; the preview was `(960,540,1920,1080)`, with aligned clear area, dimming, border, and label.
- The first negative-origin `\\.\DISPLAY2` probe exposed a transient WPF layout crash while moving from the 150% primary display to the 100% secondary display. The renderer was fixed to intersect the selection with the current render surface and defensively prevent negative draw dimensions.
- After the fix, the secondary `\\.\DISPLAY2` probe exited `0` and captured the full physical `(-2560,0,2560,1440)` monitor. The preview was `(640,360,1280,720)` with correct monitor-only coverage and aligned visuals at 100% scaling.
- One attempted parallel build/test verification caused a Release output-file lock because build and test targeted the same files concurrently. The prescribed sequence was rerun sequentially and passed; this was a verification orchestration issue, not a product defect.
- The renderer performs no logging from preview updates or rendering. Real fast-drag input remains Phase 6 work; Phase 5 verification exercised repeated WPF rendering through startup, DPI transition, and screenshot capture without visual stalls after the clipping fix.
- Monitors above or below the primary display were not available for manual visual inspection in this phase.
- User approved Phase 5 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 6: Implement Input and Cancellation State Machine

Use an explicit small state machine such as `Idle`, `Dragging`, and `Completed` to prevent duplicate completion or cancellation.

Implement:

- Left-button down starts a drag and captures the mouse.
- Mouse movement updates a clamped physical endpoint and invalidates the overlay rendering.
- Left-button up releases capture and completes a nonzero selection.
- Reverse drags normalize correctly.
- `Esc`, right-click, zero-area release, deactivation, focus loss, and unexpected capture loss cancel once.
- Middle and extra buttons and non-`Esc` keys are ignored.
- Pointer movement beyond monitor edges clamps the endpoint without calling cursor-clipping APIs.

Take care not to treat the expected mouse-capture release during successful completion as an unexpected cancellation.

Verification gate:

- Every cancellation path closes the overlay once.
- Dragging in all four directions yields matching preview values.
- `Alt+Tab` cancels and leaves no hidden topmost window.
- Run all available tests and the phase-specific manual checks, update documentation and phase notes, and stop for user approval before Phase 7.

#### Phase 6 Implementation Notes

Implemented on 2026-06-14:

- Added an explicit `Idle`, `Dragging`, and `Completed` interaction state machine. It owns drag start, preview normalization, endpoint clamping, zero-area detection, and exactly-once completion/cancellation decisions.
- Connected left-button drag input, mouse capture, live preview updates, and left-button release to `SelectionWindow` without adding mouse-move logging.
- Added cancellation for `Esc`, right-click, deactivation, keyboard focus loss, and unexpected mouse-capture loss. Expected capture release after completion or cancellation cannot produce a second terminal event.
- Kept middle/extra mouse buttons and non-`Esc` keys inert, and continued to clamp only the logical endpoint without cursor confinement.
- Replaced the Phase 5 two-second diagnostic preview with minimal Phase 6 app wiring that logs the result or cancellation reason, closes the overlay, and shuts down. Clipboard serialization and writes remain deferred to Phase 7.
- Added exclusive-edge snapping for the monitor's final physical pixel. This permits half-open selections to end at `Right`/`Bottom` even when the monitor lies on the virtual desktop's outer edge and Windows cannot move the cursor beyond its final pixel.
- Added state-machine tests for all drag directions, monitor-local output, clamping, `1 x 1`, zero-area cancellation, ignored pre-drag updates, terminal deduplication, and expected capture release. Added DPI-aware coordinate tests for final-pixel exclusive-edge snapping.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed; both projects were up to date. The first sandboxed attempt could not read the user-level NuGet configuration, and the same command passed after granting the required read permission.
- Debug build: passed with 0 warnings and 0 errors.
- Release build: passed with 0 warnings and 0 errors.
- Debug tests: 53 passed, 0 failed, 0 skipped.
- Release tests: 53 passed, 0 failed, 0 skipped.
- A DPI-aware Win32 input probe exercised the real Release overlay on primary `\\.\DISPLAY1` at 150% and left-side `\\.\DISPLAY2` at 100% with a negative X origin.
- All four drag directions produced the expected normalized physical results. `1 x 1`, all four primary-monitor edges, beyond-edge dragging, and a reverse drag on the negative-origin monitor also matched expected monitor-local values.
- The first outer-right-edge probe exposed a `3839` endpoint because the cursor cannot move beyond the virtual desktop's final physical pixel. The exclusive-edge snap was added, covered by tests, rebuilt, and the right/bottom probes then reached `3840`/`2160` as required.
- Zero-area release, `Esc`, right-click, `Alt+Tab`, programmatic focus transfer, and forced unexpected capture loss each closed the overlay once with the expected cancellation reason.
- A non-`Esc` key, middle click, and X-button click left the overlay active and did not alter a subsequent valid selection.
- Every probe process exited after its terminal event, confirming no hidden topmost overlay remained. Clipboard behavior was not exercised because Phase 6 intentionally performs no clipboard access.
- User approved Phase 6 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 7: Implement Clipboard Output

Create `ClipboardWriter` around WPF clipboard APIs:

- Run clipboard access on the WPF STA dispatcher thread.
- Use the tested bounded retry policy for transient clipboard exceptions.
- Write only after receiving a valid completed selection.
- Preserve the previous clipboard on every cancellation path.
- Return a structured success/failure result rather than directly terminating the process.

On exhausted retries, show one error dialog containing the JSON and retain exit code `3`.

Verification gate:

- Successful capture puts the exact expected text on the clipboard with no trailing newline.
- A simulated transient failure retries and succeeds.
- An exhausted failure displays the JSON once and exits as a failure.
- Run the complete solution test suite and clipboard manual checks, update documentation and phase notes, and stop for user approval before Phase 8.

#### Phase 7 Implementation Notes

Implemented on 2026-06-14:

- Added `ClipboardWriter` around WPF `Clipboard.SetText`. Every clipboard call is dispatched through the configured WPF dispatcher, including calls initiated from a non-dispatcher thread.
- Reused `ClipboardRetryExecutor` with five attempts and 50 ms policy delays. Retry classification is limited to `ExternalException` instances carrying `CLIPBRD_E_CANT_OPEN` (`0x800401D0`); unrelated failures return immediately as structured failures.
- Wired valid `SelectionCompleted` events through `SelectionJsonSerializer` and `ClipboardWriter`. Successful writes close and shut down without a notification. Cancellation handlers remain clipboard-free.
- Added one exhausted-failure path that logs the exception and JSON, displays one concise dialog containing the JSON, preserves the previous clipboard, and exits with code `3`. Full lifecycle and all other exit-code orchestration remain Phase 8 work.
- Added deterministic writer tests for exact dispatcher-thread text, transient retry success, exhausted retries, non-transient failure, and HRESULT classification.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed; both projects were up to date. Access to the user-level NuGet configuration required the same scoped permission used by prior phases.
- Debug build: passed with 0 warnings and 0 errors.
- Release build: passed with 0 warnings and 0 errors.
- Debug tests: 58 passed, 0 failed, 0 skipped.
- Release tests: 58 passed, 0 failed, 0 skipped.
- On the 150% primary `\\.\DISPLAY1`, a representative physical selection produced exactly `{"x":300,"y":300,"width":450,"height":375}` with lowercase ordered properties, no whitespace, and no trailing newline. The process closed with no success notification.
- Clipboard sentinels remained unchanged after both `Esc` and right-click cancellation.
- A controlled 1.2-second clipboard lock produced two logged write attempts before success and copied the exact expected JSON after the lock cleared.
- A controlled 8-second clipboard lock exhausted all five attempts. Exactly one error dialog contained `{"x":450,"y":450,"width":450,"height":375}`, the sentinel clipboard value remained unchanged, and the process exited with code `3` after dismissal.
- Phase 8 remains unimplemented: cancellation still uses the pre-existing default process exit code, and mutex/global exception/idempotent lifecycle orchestration was not pulled forward.
- User approved Phase 7 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 8: Wire Application Lifecycle and Exit Codes

Implement startup and shutdown orchestration in `App`:

- Acquire a named mutex before creating the overlay.
- Return code `2` immediately for a second instance.
- Initialize best-effort logging.
- Install dispatcher, task, and process-level exception handlers without reporting one exception multiple times.
- Discover the active monitor.
- Show and activate the overlay.
- On successful selection, serialize, copy, close, and exit with code `0`.
- On cancellation, close and exit with code `1`.
- On monitor, clipboard, or unexpected failure, show one concise dialog and exit with code `3`.
- Release mouse capture, window resources, mutex ownership, and Serilog reliably.

Use one idempotent shutdown path so competing window and exception events cannot change an already selected exit result.

Verification gate:

- All four exit codes can be observed through controlled scenarios.
- No console window appears.
- Successful capture exits immediately without a notification.
- Starting a second process does not create a second overlay.
- Run all available automated and lifecycle manual tests, update documentation and phase notes, and stop for user approval before Phase 9.

#### Phase 8 Implementation Notes

Implemented on 2026-06-14:

- Added a named `Local\ScreenCapHelper.SelectionOverlay` mutex acquired before monitor discovery and overlay creation. A contending process creates no window and exits with code `2`; owned mutex release is tracked and disposal tolerates exceptional teardown.
- Added a thread-safe first-result-wins termination gate. Success, cancellation, second-instance rejection, startup/monitor failure, clipboard failure, and unexpected exceptions now select one terminal exit code and cannot override each other.
- Set WPF to explicit shutdown and centralized cleanup. The selected exit code is established before closing windows; cleanup releases mouse capture, closes the overlay, flushes Serilog, disposes mutex ownership, removes global handlers, and calls `Shutdown` once.
- Installed dispatcher, unobserved-task, and process-level exception handlers. Unobserved task exceptions are marked observed, dispatcher exceptions are marked handled only after centralized termination begins, and off-dispatcher failures marshal cleanup and dialog work to the WPF dispatcher with a bounded fallback.
- Failure dialogs are exactly-once through the termination gate. Startup failures use an ownerless dialog when no overlay exists; clipboard failures retain the JSON. Success, cancellation, and second-instance rejection remain silent.
- Added tests for concurrent terminal-result selection and real named-mutex contention/reacquisition, increasing the suite from 58 to 61 tests.

Verification run from `screencaphelper` on 2026-06-14:

```powershell
dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config
dotnet build ScreenCapHelper.sln --no-restore --configuration Debug
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug
dotnet build ScreenCapHelper.sln --no-restore --configuration Release
dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release
```

- Restore: passed; both projects were up to date. The sandboxed attempt could not read the user-level NuGet configuration, and the required command passed with scoped permission.
- Final Debug build: passed with 0 warnings and 0 errors.
- Final Release build: passed with 0 warnings and 0 errors.
- Final Debug tests: 61 passed, 0 failed, 0 skipped.
- Final Release tests: 61 passed, 0 failed, 0 skipped.
- A successful physical drag copied exactly `{"x":300,"y":300,"width":450,"height":375}` and exited `0` without a notification. A transient clipboard lock still retried successfully and exited `0`.
- `Esc`, right-click, and zero-area release each preserved a clipboard sentinel, removed the overlay, and exited `1`.
- While one overlay was active, a second process displayed no window and exited `2`. Cancelling the owner and immediately launching again succeeded, confirming mutex release and reacquisition.
- Controlled clipboard exhaustion displayed exactly one dialog containing the JSON, preserved the clipboard, and exited `3`.
- A named wait-handle type collision forced a controlled startup failure before overlay creation. Exactly one ownerless `Could not start screen selection.` dialog appeared and the process exited `3`.
- The lifecycle harness observed one overlay window and zero `ConsoleWindowClass` windows during normal launch. Every probe process terminated with no hidden topmost overlay left behind.
- Recent graceful-exit logs contain flushed shutdown records for exercised exit codes `0`, `1`, and `3`. Second-instance logging remained best-effort because the active owner held the current log file; the rejected process still exited cleanly with code `2`.
- The first restricted runtime attempt could not call `GetCursorPos`, which exercised the startup-failure path and exposed a null owner-window dialog bug. The ownerless overload was added, rebuilt, and verified by the controlled startup-failure probe.
- User approved Phase 8 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 9: Add Publish and Git Hygiene

Add `publish.ps1` with strict error handling. It must:

- Resolve all paths from the script directory.
- Verify the publish target is exactly `screencaphelper/publish` before deleting prior generated output.
- Restore, test Release, and publish Release for `win-x64`.
- Set self-contained and single-file publishing.
- Copy the committed `appsettings.json` beside the executable if publish does not already do so.
- Verify that the final folder contains `ScreenCapHelper.exe` and `appsettings.json`.

Update the repository `.gitignore` with scoped rules for:

```text
/screencaphelper/publish/
/screencaphelper/**/log-latest.txt
/screencaphelper/**/log-latest.*.old
```

Verification gate:

- Running `publish.ps1` from any working directory succeeds.
- The output is self-contained and starts on a machine without relying on the installed .NET desktop runtime.
- Generated output and logs do not appear in `git status`.
- Record the publish artifact contents and verification, update documentation and phase notes, and stop for user approval before Phase 10.

#### Phase 9 Implementation Notes

Implemented on 2026-06-14:

- Added `publish.ps1` with strict PowerShell error handling. Every repository path is resolved from `$PSScriptRoot`; the script temporarily enters that directory so `dotnet` consistently discovers the repository `global.json`, then restores the caller's original location.
- The script restores the isolated solution through the root `NuGet.Config`, builds and tests Release, restores `win-x64` publish assets, and publishes `ScreenCapHelper.csproj` with `--self-contained true` and `PublishSingleFile=true`. Publish properties remain script-scoped and do not alter normal project builds.
- Publish cleanup resolves and validates the exact `<screencaphelper>/publish` absolute path, parent, and leaf name. It rejects files and reparse points before recursive deletion, recreates only that directory, copies `appsettings.json`, verifies required artifacts, and compares the source and published configuration SHA-256 hashes.
- Added only the requested scoped `.gitignore` rules for generated ScreenCapHelper publish output, active logs, and rotated logs.
- The .NET 9 WPF single-file publication emits five native support DLLs in addition to the contractual executable and configuration file. The final artifact inventory is: `appsettings.json` (435 bytes), `D3DCompiler_47_cor3.dll` (4,741,488 bytes), `PenImc_cor3.dll` (157,992 bytes), `PresentationNative_cor3.dll` (1,235,240 bytes), `ScreenCapHelper.exe` (126,745,374 bytes), `vcruntime140_cor3.dll` (124,544 bytes), and `wpfgfx_cor3.dll` (1,955,624 bytes).

Verification performed on 2026-06-14:

- From `screencaphelper`: `dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config`; `dotnet build ScreenCapHelper.sln --no-restore --configuration Debug`; `dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Debug`; `dotnet build ScreenCapHelper.sln --no-restore --configuration Release`; `dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release`.
- Debug and Release builds each completed with 0 warnings and 0 errors. Debug and Release tests each passed 61, failed 0, and skipped 0.
- From `screencaphelper` and separately from `C:\tmp`: `powershell -NoProfile -ExecutionPolicy Bypass -File <absolute-path-to-screencaphelper>\publish.ps1`. Both successful script runs rebuilt and retested Release with 0 warnings/errors and 61 passing tests before publishing.
- The non-script-directory run used SDK `9.0.315` selected through the repository `global.json`. An initial probe exposed current-directory SDK discovery selecting an installed .NET 10 preview; pushing the script directory around `dotnet` calls fixed that portability defect before final verification.
- A stale marker inside `publish` was removed by the next run while a sibling `publish-safety-neighbor.marker` remained untouched. The temporary sibling marker was removed after the check.
- The published executable PE machine is `0x8664` (AMD64). Publish arguments and output confirm `win-x64`, self-contained, single-file deployment; no managed application DLL, `.deps.json`, or `.runtimeconfig.json` is present. WPF native support DLLs remain beside the bundle as permitted by the deployment contract.
- The published executable was launched directly from `screencaphelper/publish` by a probe running in `C:\tmp`. It created a visible overlay, accepted `Esc`, and exited cleanly with cancellation code `1`, independently of `bin` output.
- Published `appsettings.json` matched the committed source with SHA-256 `09AAD1946F9120A44601D39F9F8542A358E6C3A66A029A3F776CF61374D80E46`.
- `git check-ignore -v` matched the new scoped rules for `publish/ScreenCapHelper.exe`, `log-latest.txt`, and `log-latest.20260614-120000.old`. Generated output and representative logs were absent from `git status`; the pre-existing root `README.md`, `plan-testharness.md`, `.idea`, `Fixtures`, and `runtime-deps` changes remained visible.
- Final review found no modification to `MHookGpuScreenCap.sln`, no project references to existing repository projects, and no Phase 10 work was started.
- User approved Phase 9 and requested its commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 10: Documentation and Final Validation

Complete `README.md` with:

- Purpose and exact clipboard format.
- Build, test, and publish commands.
- How to assign a Windows shortcut key to the executable externally.
- Exit-code table.
- Log location and rotation behavior.
- Known constraints, especially monitor-local coordinates and one-monitor selection.
- The manual smoke-test checklist.

Run final validation:

1. Build the isolated solution in Release.
2. Run all unit tests.
3. Run `publish.ps1`.
4. Execute the full manual smoke-test checklist.
5. Inspect the published folder and launch behavior.
6. Review `git diff` and confirm no root solution/project integration or unrelated file changes.

Completion gate:

- Every acceptance criterion in this document is satisfied.
- Any untestable hardware-specific case is explicitly recorded in `README.md` as a residual verification item rather than silently assumed.
- Update final implementation notes and the progress tracker, present complete verification results, and ask whether the user wants the completed tool committed.

#### Phase 10 Implementation Notes

Implemented on 2026-06-14:

- Completed `README.md` with purpose and exact JSON, build/test/publish commands, external Windows shortcut-key setup, exit codes, logging behavior, deployment requirements, known constraints, the manual smoke checklist, final evidence, and explicit hardware-specific residual verification.
- Final published-app validation exposed that `Serilog.Settings.Configuration` assembly auto-discovery did not create a file sink from the bundled single-file executable. Added explicit sink and enricher assembly names under `Serilog:Using` in `appsettings.json`; this keeps logging best-effort while making the configured published file sink deterministic.
- Corrected the deployment description to retain the .NET 9 WPF reality: managed application content is single-file, while five required native support DLLs remain beside `ScreenCapHelper.exe` and `appsettings.json`.

Verification performed on 2026-06-14:

- From `screencaphelper`: `dotnet restore ScreenCapHelper.sln --configfile ..\NuGet.Config`; `dotnet build ScreenCapHelper.sln --no-restore --configuration Release`; `dotnet test ScreenCapHelper.sln --no-restore --no-build --configuration Release`. The final Release build completed with 0 warnings and 0 errors; 61 tests passed, 0 failed, and 0 skipped.
- From `C:\tmp`: `powershell -NoProfile -ExecutionPolicy Bypass -File <absolute-path-to-screencaphelper>\publish.ps1`. The script restored, rebuilt with 0 warnings/errors, reran all 61 tests successfully, and published `win-x64` self-contained single-file managed application content.
- Final deployable inventory was `appsettings.json` (588 bytes), `D3DCompiler_47_cor3.dll` (4,741,488), `PenImc_cor3.dll` (157,992), `PresentationNative_cor3.dll` (1,235,240), `ScreenCapHelper.exe` (126,745,374), `vcruntime140_cor3.dll` (124,544), and `wpfgfx_cor3.dll` (1,955,624). The configuration SHA-256 was `764986E8DADDF2219FBDEC79561B3ADB98DEBE1EA9B8F27A7836A1C3076DF5B4`; the executable SHA-256 was `15AEF38088932149BF46F296955732B7693D3F606D3EA5C743274D340878FFE7`.
- Published desktop probes ran on `\\.\DISPLAY1` at physical bounds `(0,0,3840,2160)` and DPI `(144,144)`, and `\\.\DISPLAY2` at `(-2560,0,2560,1440)` and DPI `(96,96)`. Exact selections on both monitors copied expected monitor-local JSON and exited `0`; all four drag directions normalized correctly; a Per-Monitor V2 probe produced an exact `1 x 1` rectangle.
- `Esc`, right-click, zero-area release, and `Alt+Tab` preserved seeded clipboard text and exited `1`. A concurrent launch exited `2` without a second overlay. All probe processes terminated, and only the WPF top-level window class was observed, with no console window.
- Two post-fix graceful launches created `log-latest.txt`, rotated it to `log-latest.20260614-184940.old`, and flushed shutdown records. Later success logs recorded both monitor identities, physical bounds, DPI, selections, clipboard attempts, and exit code `0`.
- Controlled Phase 8 checks remain the evidence for clipboard retry exhaustion, one-dialog failure handling, unwritable-log operation, and failure exit code `3`; the final configuration-only logging fix did not alter those lifecycle paths. Final hardware did not provide 125% scaling or monitors positioned right, above, or below the primary, so those overlay-alignment and edge-placement checks are explicit residual items in `README.md`.
- `git diff --check` passed for the ScreenCapHelper scope. `MHookGpuScreenCap.sln` was unchanged, the isolated projects reference only each other, generated publish/log files remained ignored, and the pre-existing unrelated root changes were not edited or staged.
- User approved Phase 10 and the Phase 11 desktop-integration test plan and requested their commit on 2026-06-14. The resulting commit hash is reported in the session record because a commit cannot contain its own hash.

### Phase 11: Add Automated Desktop Integration Tests

Implement the C# desktop-integration suite specified in [`DESKTOP-INTEGRATION-TEST-PLAN.md`](DESKTOP-INTEGRATION-TEST-PLAN.md). The suite must convert the highest-value Phase 6 through Phase 10 PowerShell desktop probes into repeatable xUnit tests without adding publishing tests.

Required scope:

- Add `ScreenCapHelper.DesktopTests` to the isolated solution as a separate Windows-only, non-parallel xUnit project.
- Launch the normal Release build output as an external process and drive real Win32 keyboard/mouse input through a reusable C# harness.
- Cover exact successful selections in all directions, `1 x 1`, monitor-edge clamping, monitor-local coordinates, clipboard preservation on cancellation, ignored inputs, exit codes `0` through `3`, single-instance rejection/reacquisition, transient and exhausted clipboard contention, startup failure reporting, log creation/rotation/flushing, no-console behavior, and process/overlay cleanup.
- Run capability-based monitor and DPI cases against every configuration available on the test runner, with explicit skips for unavailable optional topologies/scales.
- Add a dedicated interactive Windows CI job and retain the existing deterministic unit project as the fast, headless suite.
- Keep publishing entirely out of the desktop test project: do not invoke `publish.ps1`, inspect `publish`, or test deployment artifacts.

Implementation constraints and prior PowerShell examples are recorded in `DESKTOP-INTEGRATION-TEST-PLAN.md`. In particular, the C# harness must use Per-Monitor V2 awareness and `SendInput`; Phase 10 proved that a DPI-virtualized controller computes incorrect physical expectations and that posted key messages do not exercise WPF's normal input path.

Verification gate:

- Release build and all existing unit tests pass with 0 warnings and 0 errors.
- The new desktop project passes every baseline scenario on an unlocked interactive Windows desktop.
- A second run passes without leaked processes, overlays, mutex ownership, clipboard locks, modified cursor state, or stale suite-owned permissions.
- CI records explicit results/skips for monitor topology and DPI capabilities.
- The manual checklist is updated to retain only subjective visual checks and hardware configurations absent from CI.
- Update implementation notes and documentation, present exact unit/desktop test totals, and stop for user approval before committing.

#### Phase 11 Implementation Notes

- Added the serialized Windows-only `ScreenCapHelper.DesktopTests` xUnit project to the isolated solution. Its reusable harness discovers windows by process ID, drives real keyboard and mouse transitions through `SendInput`, uses physical cursor and Per-Monitor V2 coordinate APIs, controls the clipboard from STA threads, holds clipboard ownership for contention cases, inspects and dismisses dialogs, validates logs, and performs bounded suite-owned cleanup.
- Added automated coverage for all drag directions, exact `1 x 1`, all monitor edges, every attached monitor, cancellation and ignored input, exit codes `0` through `3`, mutex rejection and reacquisition, transient and exhausted clipboard contention, startup wait-handle collision, no-console/no-success-dialog behavior, log creation/rotation/flushing, unwritable logging, and process/overlay cleanup.
- Added capability reporting for 96, 120, and 144 DPI plus negative, right, above, and below monitor topologies. Discovery-time xUnit skips record precise reasons when optional hardware is absent.
- Desktop testing exposed a mixed-DPI input defect when WPF created the overlay HWND at primary-monitor DPI before moving it to a lower-DPI display. Mouse handlers now use the physical screen coordinates attached to each Win32 mouse message, preserving event timing and monitor-local physical pixels independently of stale WPF DIP state.
- Added `.github/workflows/screencaphelper-desktop-tests.yml` for an exclusive unlocked self-hosted Windows runner. It restores and builds Release, runs the 61 headless unit tests and serialized desktop suite separately, and uploads TRX results plus application logs even on failure. The workflow has not been executed from this local session because no GitHub interactive runner is available here.
- Updated `README.md` so the default test commands remain headless and the manual checklist contains only subjective visual checks and unavailable hardware configurations. Publishing remains outside the desktop project and workflow.
- Local verification on 2026-06-14 completed with 0 build warnings/errors, 61 unit tests passed, and two consecutive desktop runs each reporting 25 passed, 0 failed, and 4 skipped. Skips were 125% DPI and monitors positioned right of, above, or below the primary; 100%, 150%, and negative-origin capabilities were present.

## Publish Workflow

Add `publish.ps1` that:

1. Restores the isolated solution.
2. Runs the unit tests in Release configuration.
3. Publishes `ScreenCapHelper` for `win-x64` as self-contained and single-file.
4. Clears and recreates `screencaphelper/publish` only after resolving and verifying that the target is the expected directory.
5. Places and verifies these required application files in `publish`:

   ```text
   ScreenCapHelper.exe
   appsettings.json
   ```

   The selected .NET 9 WPF runtime may also emit native support DLLs beside the single-file managed application bundle; those files are part of the deployment and must remain with the executable.

6. Fails on restore, test, or publish errors.

Expected publish properties include:

```xml
<RuntimeIdentifier>win-x64</RuntimeIdentifier>
<SelfContained>true</SelfContained>
<PublishSingleFile>true</PublishSingleFile>
```

Framework-dependent and ARM64 artifacts are not required.

## Git Hygiene

- Ignore `screencaphelper/publish/`.
- Ignore `log-latest.txt` and rotated `log-latest.*.old` files. The repository already ignores `*.log`, but these files use `.txt` and `.old` extensions and need explicit rules.
- Do not commit build output, test results, generated executables, or local IDE state.
- Commit `appsettings.json` because it is part of the deployment contract.

## Acceptance Criteria

The implementation is complete when:

1. `ScreenCapHelper.exe` launches directly into an overlay on the monitor under the pointer.
2. A left-button drag in any direction produces correct monitor-local physical-pixel bounds.
3. A successful release puts exactly the agreed compact JSON on the clipboard and exits with code `0` without a notification.
4. Selection cannot extend beyond the starting monitor.
5. The visual overlay, label, cyan border, and DPI alignment behave correctly on scaled displays.
6. Cancellation paths preserve the clipboard and exit with code `1`.
7. Concurrent launch is rejected with code `2`.
8. Clipboard and unexpected failures are logged, reported once, and exit with code `3`.
9. Logging follows the repository pattern, writes beside the executable when possible, rotates previous logs, and never prevents capture.
10. Unit tests pass and the manual smoke-test checklist has been completed on Windows.
11. `publish.ps1` produces a self-contained `win-x64` deployment in `screencaphelper/publish` containing `ScreenCapHelper.exe`, `appsettings.json`, and the native WPF support DLLs required by the selected .NET servicing version.
