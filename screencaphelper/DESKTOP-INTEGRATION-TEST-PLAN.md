# ScreenCapHelper Desktop Integration Test Plan

## Purpose

Convert the highest-value ad hoc Windows desktop probes used during implementation into repeatable C# tests that run as part of the isolated `ScreenCapHelper.sln` test suite.

These tests validate the real WPF process, Win32 input path, Windows clipboard, named mutex, dialogs, logging, exit codes, and process cleanup. They complement the deterministic unit tests; they do not replace focused unit coverage or the remaining human visual checks.

Publishing is explicitly outside this test plan. The desktop tests launch the normal Release build output, not `screencaphelper\publish`, and must not invoke or inspect `publish.ps1`.

## Proposed Project

Add a separate Windows-only xUnit project:

```text
screencaphelper/
  tests/
    ScreenCapHelper.DesktopTests/
      ScreenCapHelper.DesktopTests.csproj
      Infrastructure/
        DesktopTestEnvironment.cs
        ScreenCapHelperProcess.cs
        NativeInput.cs
        NativeWindows.cs
        ClipboardLock.cs
        ClipboardScope.cs
        DialogProbe.cs
        LogProbe.cs
      CaptureWorkflowTests.cs
      CancellationWorkflowTests.cs
      ClipboardContentionTests.cs
      LifecycleWorkflowTests.cs
      LoggingWorkflowTests.cs
```

The project should target `net9.0-windows`, use xUnit, reference the application project for build ordering only, and launch `ScreenCapHelper.exe` from `src\ScreenCapHelper\bin\Release\net9.0-windows`. It must not call application internals to simulate completion; the process boundary and real desktop APIs are the behavior under test.

## Execution Model

- Run only on Windows in an unlocked, interactive user session. A service-session or headless hosted runner is not sufficient for global mouse, keyboard, clipboard, focus, and dialog tests.
- Use a dedicated self-hosted Windows CI runner or equivalent interactive VM with a stable screen configuration.
- Disable xUnit parallelization for the entire project. Every test mutates process-global desktop state and shares the application mutex, pointer, foreground window, clipboard, and log path.
- Mark tests with a trait such as `[Trait("Category", "DesktopIntegration")]` and run them in a separate CI job after the Release build.
- Capture and restore the original cursor position, clipboard text where representable, and foreground window in `finally`/`IAsyncDisposable` cleanup.
- Apply bounded timeouts to process startup, window discovery, input completion, dialog discovery, and process exit. On timeout, terminate only processes started by the test and include window/process diagnostics in the failure.
- Before and after every test, assert that no `ScreenCapHelper` process or owned top-level window remains. Do not allow a failed test to leave a topmost overlay active.
- Use a collection fixture to serialize tests and perform suite-level cleanup. Tests should use unique clipboard sentinels and temporary working directories.
- Do not depend on fixed monitor sizes or origins. Query physical monitor bounds and DPI at runtime after setting the test process to Per-Monitor DPI Aware V2.
- Treat additional monitors and DPI combinations as capability-based tests. Run them when present; otherwise report a precise skip reason. The baseline single-monitor workflow must not be skipped on the interactive CI runner.

Suggested CI command, run after building Release:

```powershell
dotnet test tests\ScreenCapHelper.DesktopTests\ScreenCapHelper.DesktopTests.csproj `
  --no-restore --no-build --configuration Release `
  --filter Category=DesktopIntegration
```

## C# Harness Design

### Process and Window Control

`ScreenCapHelperProcess` should start the Release executable with `ProcessStartInfo`, retain the process ID, wait until exactly one visible top-level window owned by that process appears, and expose bounded `WaitForExitAsync` and cleanup methods.

`NativeWindows` should centralize P/Invoke for `EnumWindows`, `GetWindowThreadProcessId`, `GetClassName`, `GetWindowRect`, `IsWindowVisible`, `SetForegroundWindow`, and any message-free foreground activation helper required by the tests. Window ownership must be determined by process ID rather than title text.

### Input

`NativeInput` should use `SendInput` for keyboard and mouse input. `SetCursorPos` is acceptable for deterministic pointer placement, but button and key transitions should use `SendInput` rather than posting `WM_KEYDOWN`/`WM_KEYUP`; Phase 10 showed that posted messages do not exercise WPF's normal input path.

The test process must call `SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)` before querying monitor coordinates or moving the pointer. This avoids the 150% DPI virtualization that initially turned an intended `80 x 60` drag into a physical `120 x 90` drag.

### Clipboard

Use an STA helper thread for normal `System.Windows.Clipboard` reads and writes. `ClipboardScope` should seed a unique sentinel, read exact text, and restore the previous text where possible.

`ClipboardLock` should P/Invoke `OpenClipboard` and hold ownership for a bounded interval. It must support both transient contention, released before retries are exhausted, and exhaustion, held until the application displays its failure dialog.

### Dialogs and Failures

`DialogProbe` should discover dialogs owned by the process, assert that exactly one appears, read its text through Windows UI Automation or focused Win32 dialog APIs, and dismiss it. Tests must verify the expected message/JSON before dismissal and then assert exit code `3`.

The startup-failure scenario can reproduce the previous named wait-handle collision by creating a non-mutex named wait handle with `Local\ScreenCapHelper.SelectionOverlay` before launching the application. The test must prove one ownerless startup dialog and no overlay.

### Logs

Launch from the normal Release output directory with its copied `appsettings.json`. `LogProbe` should remove only test-created ScreenCapHelper logs before a logging test, then assert active-log creation, timestamped rotation, relevant records, and flushed shutdown lines. It must use a suite-owned copied build directory when destructive cleanup or unwritable-directory tests are required, never the repository's source files.

## Required Automated Scenarios

### 1. Successful Selection

Automate these as parameterized C# tests:

- Drag down-right, down-left, up-right, and up-left. Assert exit code `0`, exact compact JSON, monitor-local coordinates, positive dimensions, property order, no whitespace, and no trailing newline.
- Perform an exact physical `1 x 1` drag and assert `width:1` and `height:1`.
- Start from each available monitor, make a known physical drag, and assert local coordinates independent of a negative virtual-desktop origin.
- Drag beyond left, top, right, and bottom edges and assert the result is clamped to the starting monitor's half-open physical bounds.
- Assert no success dialog appears, no console window is owned by the process, and no process/window remains after exit.

### 2. Cancellation and Ignored Input

For every cancellation test, seed the clipboard with a unique sentinel and assert exit code `1`, unchanged clipboard text, and complete overlay/process cleanup:

- `Esc`.
- Right-click.
- Left-button press/release without movement.
- `Alt+Tab` or deterministic foreground-window transfer causing deactivation/focus loss.
- Forced unexpected mouse-capture loss, if a reliable C# harness mechanism can reproduce it without application hooks.

Also verify that a non-`Esc` key, middle click, and X-button do not terminate the overlay and do not prevent a subsequent valid selection.

### 3. Single Instance and Mutex Lifecycle

- Start an owner process and wait for its overlay.
- Start a second process and assert exit code `2`, no second overlay, and no dialog.
- Cancel the owner, immediately start a third process, and assert that it acquires the mutex and displays an overlay. Cancel it cleanly and assert exit code `1`.

### 4. Clipboard Contention

- Hold the clipboard long enough to force at least one transient retry, release it before exhaustion, then assert eventual exact JSON and exit code `0`.
- Hold the clipboard through all retries. Assert the original clipboard sentinel remains, exactly one error dialog contains the attempted JSON, the process exits `3` after dismissal, and no overlay remains.

Timing assertions should be tolerant. Verify observable attempts through logs rather than requiring millisecond-exact delays.

### 5. Startup Failure and Exactly-Once Reporting

- Create the named wait-handle type collision before process startup.
- Assert no overlay appears, exactly one ownerless `Could not start screen selection.` dialog appears, dismissal leads to exit code `3`, and the process terminates cleanly.

This protects the null-owner dialog path that failed during the original restricted runtime probe.

### 6. Logging Lifecycle

- Run a graceful cancellation and assert `log-latest.txt` contains startup, monitor bounds/DPI, cancellation reason, and flushed exit code `1`.
- Run again and assert the previous active log is renamed to one timestamped `.old` file while a new active log is created.
- Run a successful selection and assert selection bounds, clipboard attempt/success, and exit code `0` are flushed.
- Run from a suite-owned directory where log creation is denied, then assert capture still succeeds or cancels normally without a logging-error dialog. Restore permissions in cleanup.

### 7. Environment-Conditional Monitor and DPI Coverage

- Enumerate all attached monitors and run a local-coordinate success case on each.
- Record and assert monitor physical bounds and X/Y DPI used by the case.
- When a negative-origin monitor exists, require the negative-origin case.
- When 100%, 125%, or 150% scaling is present, run the same exact physical selection on those displays.
- When monitors are positioned right, above, or below the primary, run edge-clamping cases there.

CI should expose the runner's monitor topology and DPI in test output. Missing optional hardware configurations should be skipped with explicit reasons, not silently counted as covered.

## Previous PowerShell Probe Examples

These excerpts document the ad hoc behavior that the C# harness must replace. They are evidence and translation guides only; the committed tests must be C#.

### Foreground Escape Cancellation

The successful probe activated the real WPF process and sent normal foreground input:

```powershell
$p = Start-Process -FilePath $exe -PassThru
$shell = New-Object -ComObject WScript.Shell
$shell.AppActivate($p.Id)
$shell.SendKeys('{ESC}')
$p.WaitForExit(10000)
```

An earlier `PostMessage(WM_KEYDOWN/WM_KEYUP)` attempt did not terminate the WPF overlay. The C# test must therefore use `SendInput` and foreground activation, not posted key messages.

### Physical Drag and Exact Clipboard JSON

The probes set Per-Monitor V2 awareness, positioned the physical cursor, pressed/released the left button, and compared exact clipboard text:

```powershell
[DpiMouseProbe]::SetProcessDpiAwarenessContext([IntPtr](-4))
[DpiMouseProbe]::SetCursorPos($startX, $startY)
[DpiMouseProbe]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
[DpiMouseProbe]::SetCursorPos($endX, $endY)
[DpiMouseProbe]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
$actual = (Get-Clipboard -Raw).TrimEnd("`r", "`n")
```

The first non-DPI-aware probe expected `80 x 60` but received the correct physical `120 x 90` on a 150% display. The C# harness must establish DPI awareness before all coordinate work.

### Concurrent Launch

```powershell
$owner = Start-Process -FilePath $exe -PassThru
$second = Start-Process -FilePath $exe -PassThru
$second.WaitForExit(10000)
# Assert $second.ExitCode -eq 2, then cancel $owner.
```

The C# version must additionally enumerate windows by process ID and prove that the second process never creates an overlay.

### Clipboard Preservation

```powershell
$marker = 'phase10-right-click'
Set-Clipboard -Value $marker
# Drive right-click, zero-area, Esc, or Alt+Tab.
$actual = (Get-Clipboard -Raw).TrimEnd("`r", "`n")
```

The C# test should use an STA clipboard helper and unique sentinels rather than PowerShell clipboard cmdlets.

### Clipboard Retry and Exhaustion

The previous harness held the real Windows clipboard open while the application attempted a selection write:

```powershell
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ClipboardProbe {
    [DllImport("user32.dll")] public static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] public static extern bool CloseClipboard();
}
'@

[ClipboardProbe]::OpenClipboard([IntPtr]::Zero)
try {
    # Drive a valid selection, then release before retry exhaustion or hold
    # until the failure dialog appears.
} finally {
    [ClipboardProbe]::CloseClipboard()
}
```

The C# fixture must own this lifecycle directly, coordinate release with observable application state, and always close the clipboard in `finally` cleanup.

### Startup Wait-Handle Collision

The startup failure probe created a named kernel object of the wrong type before launching the process:

```powershell
$collision = New-Object System.Threading.EventWaitHandle(
    $false,
    [System.Threading.EventResetMode]::ManualReset,
    'Local\ScreenCapHelper.SelectionOverlay')
try {
    $p = Start-Process -FilePath $exe -PassThru
    # Assert one ownerless startup dialog and exit code 3.
} finally {
    $collision.Dispose()
}
```

The C# test should implement the same scenario with `EventWaitHandle`, discover the dialog by process ownership, verify its message, dismiss it, and assert no overlay was created.

### Log Creation and Rotation

```powershell
1..2 | ForEach-Object {
    $p = Start-Process -FilePath $exe -PassThru
    # Activate, send Esc, wait for exit.
}
Get-ChildItem -Filter 'log-latest*'
```

The C# test must assert log content and rotation semantics, not just file presence.

## CI Integration

Add a dedicated Windows desktop-test job with these prerequisites:

1. Interactive auto-logon test account with the desktop unlocked.
2. Screen saver, sleep, automatic locking, notifications, and display power-off disabled for the job.
3. Stable display topology and documented DPI configuration.
4. Exclusive runner allocation so no other job moves the pointer, changes focus, or uses the clipboard.
5. Release build completed before the desktop test project runs.
6. Test-result and diagnostic-log collection even when a test fails.

The job should fail when the baseline desktop workflow cannot run. Optional topology/DPI cases may skip only when the corresponding hardware capability is absent.

## Definition of Done

- The new C# desktop test project is part of `ScreenCapHelper.sln` and builds with warnings as errors.
- All baseline scenarios above execute without PowerShell-generated input scripts.
- The dedicated interactive Windows CI job runs the project serially and uploads xUnit results and diagnostic logs.
- Failure cleanup proves no ScreenCapHelper process or topmost overlay remains.
- Existing deterministic tests remain fast and do not require an interactive desktop.
- Publishing and publish-folder inspection are absent from this project.
- The manual checklist is reduced to genuinely visual or unavailable-hardware checks, such as subjective border/label alignment and topology/DPI combinations not represented by CI.
