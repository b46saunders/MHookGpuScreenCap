# Desktop Capture and OCR Integration Test Harness Plan

## Purpose

Create a deterministic Windows integration test suite for the complete flow:

1. Render `example-capture.mp4` at a known desktop position.
2. Capture configured desktop regions through `DxgiScreenCapture`.
3. Pass captured pixels through the real CRNN OCR engine.
4. Verify expected text, content timing, capture correctness, and pipeline latency.

The suite will run as part of ordinary root-level `dotnet test` and fail clearly when desktop integration prerequisites are unavailable.

## Agreed Architecture

### Projects

Add a root solution containing:

- `MHookGpuScreenCap`: existing production library.
- `MHookGpuScreenCap.TestHost`: separate WPF video playback process.
- `MHookGpuScreenCap.Testing`: shared, non-packable harness library.
- `MHookGpuScreenCap.IntegrationTests`: serialized xUnit desktop integration tests.
- `MHookGpuScreenCap.Testing.UnitTests`: fast tests for harness logic.
- `MHookGpuScreenCap.TestTools`: CLI for fixture validation and draft generation.

Pin the .NET 9 SDK feature band with `global.json` and pin package versions explicitly.

### Playback Host

Use a separate `net9.0-windows` WPF process with `MediaElement`:

- Borderless, black, video-only, topmost window.
- Native-resolution 1:1 playback with no scaling.
- Physical-pixel position configured by `Left` and `Top`, defaulting to `(0, 0)` in the example configuration.
- Muted audio.
- Hidden cursor over the playback surface.
- A loopback-only gRPC endpoint implemented with Cysharp MagicOnion.
- A shared contracts assembly defines the MagicOnion service interface and MessagePack-compatible request/response DTOs without `.proto` files.
- Unary RPC operations include `LoadAsync`, `SeekAsync`, `PlayAsync`, `PauseAsync`, `GetStateAsync`, and `ShutdownAsync`.
- Responses include status, playback position, physical content rectangle, and structured errors.
- The runner supplies a unique endpoint configuration at process launch. The host binds only to `127.0.0.1`; no remote interfaces are exposed.
- Host startup readiness is discovered through a bounded MagicOnion health/readiness call rather than parsing process output.
- Process stdout and stderr are reserved for diagnostic capture and are not part of the control protocol.

Host readiness requires the window to be loaded, media opened, native dimensions known, content rectangle verified, first frame rendered, window foregrounded, and playback paused at the requested position.

### Configuration

Use an ignored local `appsettings.json`. Commit `appsettings.example.json` with placeholder paths and all harness defaults.

The OCR section is bound to strongly typed options:

```json
{
  "Ocr": {
    "ModelPath": "C:\\path\\to\\rec.onnx",
    "DictPath": "C:\\path\\to\\dict.txt",
    "MaxThreads": 24
  }
}
```

Locate settings in this order:

1. Path supplied by `MHOOK_TEST_SETTINGS`.
2. `appsettings.json` beside the test assembly.
3. Repository-root `appsettings.json`.

Configuration uses `Microsoft.Extensions.Configuration` and explicit object construction for harness components. The WPF host uses the minimal ASP.NET Core hosting infrastructure required to serve its loopback MagicOnion endpoint; this host infrastructure is not used as a general dependency-injection architecture for the test harness.

Validate all static prerequisites before opening the playback window, aggregating errors for:

- Settings schema and required values.
- OCR model and dictionary existence.
- Video, manifest, and reference asset existence.
- Unique checkpoint and region IDs.
- Rectangle bounds and first-output fit.
- Timeout and threshold ranges.
- Windows, interactive desktop, and GPU/DXGI requirements. Detect and record the selected output color space without rejecting HDR.

Model and dictionary SHA-256 hashes are recorded for diagnostics but are not asserted.

### Fixture Manifest

Commit a versioned `Fixtures/example-capture.expected.json` manifest beginning with `schemaVersion: 1`.

The manifest owns:

- Checkpoint IDs and video timestamps.
- Expected text states.
- Manually defined line regions relative to the native video content area.
- Ordered expected text per region.
- Similarity and image-comparison overrides.
- Content timing tolerances.
- Continuous-playback milestone transitions.

Each capture region represents one expected text line because the current OCR engine processes a supplied crop as one OCR input and does not perform multi-line segmentation.

Copy the MP4, manifest, and reference assets into test output through MSBuild. Build and copy the WPF host and its dependencies into a known test-output subdirectory.

### Test Layers

The suite has three desktop integration layers:

1. Playback-host contract tests for load, seek, pause, readiness, and reported rectangle.
2. Capture tests that compare DXGI crops with approved reference PNGs.
3. Full pipeline tests covering video host to DXGI capture to `OcrTextMonitor` to expected text.

Fast harness unit tests cover:

- Settings and manifest validation.
- Coordinate translation.
- Text normalization and similarity.
- Transition matching.
- MagicOnion service contract and MessagePack serialization compatibility.
- gRPC endpoint startup, timeout, cancellation, and structured-error handling.
- Artifact retention boundaries.
- Perceptual image comparison.

### Checkpoint Execution

Each approved checkpoint is a separately named xUnit theory case, such as `Checkpoint_intro_00_01_500`. Manifest parsing during discovery is guarded so malformed input creates a clear failure instead of discovering zero tests. Full parsing and validation occur again during fixture setup.

For each checkpoint:

1. Seek to the exact video timestamp.
2. Pause and wait for host readiness.
3. Poll the existing `GetFrame` API and track `FrameId` in test code.
4. Wait for two consecutive perceptually matching captured frames.
5. Capture every configured line region.
6. Run one OCR attempt per region, with no correctness retries.
7. Normalize and compare OCR output.
8. Collect all region mismatches and fail once with an aggregate report.

Production APIs remain unchanged. Fresh-frame polling and first-output DXGI inspection are implemented entirely in the testing library.

### Text Assertions

Normalize text by:

- Trimming leading and trailing whitespace.
- Collapsing internal whitespace.
- Lowercasing invariantly.
- Applying Unicode Form KC normalization.
- Normalizing typographic quotes and dashes.
- Preserving punctuation and digits.

Use normalized Levenshtein similarity:

```text
1 - editDistance(expected, actual) / max(expected.Length, actual.Length)
```

The default threshold is `0.90`. If a line crop returns multiple OCR results, discard blanks and join the remaining normalized values in returned order with one space.

Character confidence is diagnostic by default. The manifest may optionally define a minimum mean confidence. Blank checkpoints initially require genuinely empty or whitespace-only OCR output, with zero tolerated noise characters.

### Capture Assertions

Store approved reference crops as lossless PNG files named by checkpoint and region ID.

Normalize crops to grayscale and require both:

- Perceptual-hash Hamming distance of at most `6`.
- SSIM of at least `0.95`.

Thresholds may be overridden in the manifest. Save a visual diff on failure.

### Timing Assertions

Validate content timing and pipeline latency separately:

- Content text belongs to its checkpoint timestamp within the manifest tolerance.
- Capture-to-OCR latency remains below a configurable default ceiling of `2,000 ms`.

The continuous-playback smoke test:

- Plays the complete short video once.
- Polls at a configurable default interval of `100 ms`.
- Deduplicates consecutive normalized OCR output.
- Verifies a reduced set of milestone transitions in order.
- Uses a default transition tolerance of `+-500 ms`, plus measured OCR latency.
- Uses an overall timeout based on video duration plus startup and OCR allowance.

Detailed correctness belongs to checkpoint tests; the smoke test checks ordering and approximate live timing.

### Desktop and Process Rules

- Run desktop tests by default during ordinary `dotnet test`.
- Use one assembly-wide serialized xUnit desktop fixture.
- Share one playback host, capture instance, and OCR engine.
- Reuse infrastructure while independently seeking each checkpoint.
- Use an explicit prerequisite test to centralize fixture initialization failures.
- Fail rather than skip on non-Windows or unavailable prerequisites.
- Require an interactive, unlocked Windows desktop and an unobstructed configured region.
- Use the existing first-hardware-adapter, first-output capture behavior.
- Validate that the playback rectangle lies entirely within that selected output.
- Permit SDR and HDR outputs. Record the detected color space for diagnostics; OCR consumes grayscale input, and capture/reference behavior is validated on the active desktop configuration.
- Do not alter display resolution, scaling, power settings, or taskbar settings.
- Permit arbitrary display resolution and DPI scaling if native content fits.
- Use physical pixel coordinates and enforce a single captured output.
- Bring the host forward, keep it topmost, verify its rectangle, and check for overlapping top-level windows before checkpoints.
- Do not provide special taskbar detection.
- Users must avoid interacting with the configured screen region during a run.

Stage-specific configurable timeouts cover host startup, media readiness, seek/render, frame acquisition, OCR, and cleanup. Cancellation propagates through host commands, polling, OCR orchestration, and artifact generation. Cleanup uses its own short timeout and forcibly terminates the host process tree if graceful shutdown fails.

### Diagnostics and Artifacts

Use Serilog for harness diagnostics. The WPF test host configures Serilog from `appsettings.json` and always writes both console output and a discoverable latest-log file.

At host startup:

1. Resolve `../logoutput` relative to `AppContext.BaseDirectory`, not the process working directory.
2. Use `<resolved-logoutput>/log-latest.txt` as the active log.
3. If that file exists, move it to `log-latest.<yyyyMMdd-HHmmss>.old` before logger creation. If a same-second archive name already exists, add a numeric suffix rather than overwriting it.
4. Override `Serilog:WriteTo:1:Args:path` in the loaded configuration with the resolved absolute active-log path.
5. Build `Log.Logger` with `new LoggerConfiguration().ReadFrom.Configuration(configuration).CreateLogger()`.
6. Flush and close Serilog during graceful shutdown and best-effort process cleanup.

The WPF host configuration includes:

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Debug",
      "Override": {
        "Microsoft": "Warning",
        "System": "Warning"
      }
    },
    "WriteTo": [
      {
        "Name": "Console"
      },
      {
        "Name": "File",
        "Args": {
          "path": "../logoutput/log-latest.txt",
          "flushToDiskInterval": "00:00:01"
        }
      }
    ],
    "Enrich": [
      "FromLogContext",
      "WithMachineName",
      "WithThreadId"
    ]
  }
}
```

Add and pin the required Serilog configuration, console, file, and enricher packages in the host project. Create the log directory before rotating or opening the file. Log startup, resolved endpoint, media state changes, RPC calls, exceptions, and shutdown, but do not log full local OCR asset paths during routine operation.

The test harness separately writes Serilog diagnostics to xUnit output and test artifacts. Capture host stdout and stderr as supplemental diagnostics; neither stream is used for host control. On failures, include the resolved WPF `log-latest.txt` path in test output and copy the active host log into the failure artifact directory when possible.

Record:

- Checkpoint timestamp.
- Raw and normalized OCR text.
- Individual and joined OCR results.
- Character confidence.
- Similarity score.
- OCR duration.
- Windows and .NET versions.
- GPU adapter/output and display bounds.
- DPI/scaling and display color-space status.
- Video dimensions.
- OCR asset filenames and hashes.
- Relevant assembly versions.

Routine logs redact absolute OCR asset paths to filenames. File-access failures may include the necessary full path.

Always write compact per-checkpoint JSON diagnostics. Save captured PNGs and visual diffs only for failed checkpoints or generation runs. Do not produce a run-level `summary.json`.

Artifacts live under `TestResults/DesktopIntegration/<run-id>/`. At suite startup, remove older successful runs only within this directory, retain the latest success, and preserve failed or incomplete runs.

### Fixture Generation Tools

`MHookGpuScreenCap.TestTools` provides:

- `validate`: validate settings and fixtures, inspect prerequisites, initialize OCR, launch the host, and capture one diagnostic frame without changing expectations.
- `generate`: run the real WPF -> DXGI -> OCR path and produce a draft manifest plus reference PNG crops.
- Targeted generation by checkpoint ID.

Line rectangles are defined manually. The generator populates draft OCR text and captures for those regions. It never updates an approved manifest in place; promotion is an explicit manual review and replacement step.

Choose initial checkpoints by sampling throughout the video and approving a compact set that covers every distinct text state and transition boundary, including at least one blank/no-text checkpoint.

Fixture tooling must be completed before checkpoint assertion tests are implemented. Once `validate` and `generate` pass verification, stop at the phase gate and tell the user that manifest generation is ready. The phase review must include the exact command syntax derived from the implemented CLI, the resolved draft output location, and a short explanation of how to:

1. Run prerequisite validation.
2. Generate a full draft manifest and PNG references from `example-capture.mp4`.
3. Regenerate selected checkpoint IDs.
4. Review and promote the draft fixture without overwriting the approved manifest automatically.

Ask the user to run or authorize the generation flow and review the resulting draft. Do not begin checkpoint assertion implementation until the user confirms that the generated manifest and reference crops are suitable. This ensures the tests are built against actual approved fixture data rather than placeholder expectations.

### CI Scope

Design the suite so it can later run on a dedicated self-hosted Windows runner with an unlocked interactive desktop and GPU. Do not add CI workflow configuration in the initial implementation.

## Implementation Order

Work proceeds one phase at a time. Every phase has a mandatory completion gate:

1. Implement only the current phase.
2. Build the complete solution and run all tests available at that point.
3. Fix failures before presenting the phase for review. If an external prerequisite prevents a test from running, document the exact blocker and evidence instead of treating the phase as complete.
4. Update this document's progress tracker, decisions, and implementation details so it matches the repository as built.
5. Update `README.md` with any commands, prerequisites, configuration, artifacts, troubleshooting, or implementation-status changes introduced by the phase.
6. Present the completed changes and verification results to the user.
7. Ask whether the user is happy with the phase and whether they want to commit it.
8. Do not begin the next phase until the user approves proceeding. If a commit is requested, create and verify that commit before starting the next phase.

The implementation phases are:

1. **Foundations:** Add the solution, pinned SDK/packages, project structure, configuration models, validation, host protocol, and documentation.
2. **Host and capture:** Implement the WPF playback host and DXGI capture/reference tests.
3. **Fixture tooling:** Implement OCR pipeline construction, `TestTools validate`, `TestTools generate`, targeted draft regeneration, draft manifests, PNG reference capture, and tool-specific artifacts. Build and test the tool against the real WPF -> DXGI -> OCR path.
4. **Fixture approval gate:** Prompt the user that generation is ready, provide the exact commands and output paths, generate or have the user generate a real draft fixture, and wait for approval of the manifest and reference crops. This phase contains no checkpoint assertion implementation.
5. **OCR checkpoint tests:** Implement manifest-driven OCR checkpoint theory cases, text/image assertions, timing checks, and failure artifacts using the approved real fixture.
6. **Continuous playback:** Implement the continuous-playback milestone smoke test.
7. **Hardening:** Add comprehensive harness unit tests, retention cleanup, and final documentation.

## Phase 1 Implementation Notes

- Added `MHookGpuScreenCap.sln` with the production project, the six planned harness projects, and a dedicated `MHookGpuScreenCap.Contracts` assembly shared by the WPF host and client-side testing code.
- Added `global.json` for the .NET 9 `9.0.3xx` feature band (`9.0.300` with `latestPatch`), resolving to installed SDK `9.0.315` during verification.
- Pinned every new package reference explicitly. MagicOnion contracts/client/server use `7.10.1`; MessagePack uses `3.1.7`; configuration packages use `9.0.10`; host Serilog packages are pinned to their selected stable versions; xUnit uses `2.9.3` with runner `2.8.2` and test SDK `17.12.0`.
- Added MessagePack-compatible unary playback service contracts for load, seek, play, pause, state/readiness, and shutdown operations with playback state, physical content rectangle, and structured errors.
- Added strongly typed settings and schema-versioned fixture manifest models, ordered settings discovery, JSON binding, aggregate settings/manifest validation, and desktop prerequisite/output-fit validation.
- Added root `appsettings.example.json`; only the root local `/appsettings.json` is ignored, allowing the host's committed Serilog `appsettings.json` to remain tracked.
- Added WPF host logging bootstrap with executable-relative log location, collision-safe latest-log rotation, configuration path override, console/file sinks, enrichers, and graceful flushing. Playback and MagicOnion server lifecycle remain deferred to Phase 2.
- The sample MP4 and complete WPF host output are copied by MSBuild into known integration-test output subdirectories. No approved manifest or reference PNG was invented.
- Production APIs are unchanged. The production project excludes the new `tests` tree from its default recursive compile items.
- Verification on June 14, 2026: `dotnet restore MHookGpuScreenCap.sln --configfile NuGet.Config` succeeded; `dotnet build MHookGpuScreenCap.sln --no-restore --configuration Debug` succeeded with 0 warnings and 0 errors; root-level `dotnet test --no-restore --no-build --configuration Debug` passed 10 tests (8 unit, 2 integration scaffold), with 0 failed and 0 skipped.

## Phase 2 Implementation Notes

- Replaced the placeholder host window with a DPI-aware borderless black topmost WPF `MediaElement` surface. The host loads the sample video at native 1:1 size, positions it using requested physical pixels, mutes audio, hides the cursor, seeks by briefly rendering before pausing, raises the window, and reports its verified Win32 physical rectangle.
- Added a Kestrel/MagicOnion server bound explicitly to HTTP/2 on `127.0.0.1` at the runner-provided port. The playback service implements load, seek, play, pause, state/readiness, and shutdown with RPC cancellation and structured playback errors.
- Added a reusable client/process owner with unique loopback endpoint allocation, startup probing, per-call deadlines/cancellation, stdout/stderr diagnostics, stable host-log reporting/copying, graceful shutdown, and bounded process-tree termination fallback.
- Added first-hardware-adapter/first-output inspection, interactive desktop and display color-space detection, physical coordinate translation, Z-order-aware top-level-window overlap detection, and test-side fresh/stable frame polling through the unchanged production `IFrameProvider` and `DxgiScreenCapture` APIs. HDR and SDR are both accepted; color space remains diagnostic metadata.
- Added serialized desktop tests for explicit prerequisites, the complete playback-host contract, exact native `1574x866` positioning at `(0, 0)`, loopback binding, stable log creation, structured errors, and the intended DXGI crop path. Added fast tests for coordinates, frame polling/comparison, client cancellation, missing executables, and startup process exits.
- No OCR initialization, OCR assertions, fixture manifest, reference image generation, or Phase 3 behavior was added. Production capture and OCR APIs remain unchanged.
- Verification on June 14, 2026: `dotnet restore MHookGpuScreenCap.sln --configfile NuGet.Config` succeeded. `dotnet build MHookGpuScreenCap.sln --no-restore --configuration Debug` succeeded with 0 warnings and 0 errors. Root `dotnet test --no-restore --no-build --configuration Debug` passed all 21 tests: 18 unit tests and 3 serialized desktop integration tests, with 0 failed and 0 skipped. The real HDR desktop run loaded and controlled the native `1574x866` WPF video host, opened Desktop Duplication, captured the full reported video rectangle, and observed a subsequent varied live-playback frame through the unchanged production `DxgiScreenCapture` API.

## Phase 3 Implementation Notes

- Replaced the placeholder `MHookGpuScreenCap.TestTools` executable with tested `help`, `validate`, full `generate`, and repeatable `--checkpoint` targeted-generation commands. Settings support explicit `--settings` plus the established environment/assembly/repository lookup order. The build copies the complete WPF host under `TestHost` and removes the host-only Serilog configuration from the tool root so it cannot be mistaken for harness settings.
- Added a separate schema-versioned generation-spec model for manually authored video duration, checkpoint timestamps, and native-pixel line rectangles. Static validation aggregates settings, files, dimensions, duration bounds, IDs, rectangles, thresholds, and requested checkpoint IDs before desktop startup.
- Added strongly typed `CrnnOcrEngine` construction from `Ocr.ModelPath`, `Ocr.DictPath`, and `Ocr.MaxThreads`; one engine and one OCR attempt are used per tool run/line crop. OCR timeout and cancellation paths wait for in-flight inference to quiesce before disposal.
- Added the real WPF -> MagicOnion -> DXGI -> OCR runner using existing host, coordinate, occlusion, and `FrameId` stability helpers. It records checkpoint/host timestamps, capture/OCR duration, frame ID, dimensions, raw/normalized text, character confidence, GPU/output/color space, runtime metadata, and redacted OCR asset names plus SHA-256 hashes.
- Draft output is isolated from approved fixtures. Full generation requires an empty output directory. Targeted generation replaces only requested checkpoints in an existing `draft.expected.json` and preserves unrelated draft entries. Approved fixture directories are rejected. Reference names are deterministic `<checkpoint>--<region>.png` files under `references/`; PNG encoding is lossless. Tool diagnostics include `tool.log`, per-region JSON, and copied WPF `log-latest.txt` on host-related failure. No run-level `summary.json` is produced.
- Implemented command syntax:
  - Validate: `dotnet run --project tests/MHookGpuScreenCap.TestTools -- validate --settings .\\appsettings.json --spec .\\Fixtures\\example-capture.generate.json --output .\\TestResults\\DesktopIntegration\\phase3-validate`
  - Full draft: `dotnet run --project tests/MHookGpuScreenCap.TestTools -- generate --settings .\\appsettings.json --spec .\\Fixtures\\example-capture.generate.json --output .\\TestResults\\DesktopIntegration\\example-capture-draft`
  - Targeted draft merge: `dotnet run --project tests/MHookGpuScreenCap.TestTools -- generate --settings .\\appsettings.json --spec .\\Fixtures\\example-capture.generate.json --output .\\TestResults\\DesktopIntegration\\example-capture-draft --checkpoint intro --checkpoint title`
  - Full/targeted draft manifest: `TestResults/DesktopIntegration/example-capture-draft/draft.expected.json`; references: `TestResults/DesktopIntegration/example-capture-draft/references/`. Omitting `--output` creates `TestResults/DesktopIntegration/<command>-<UTC timestamp>-<process id>/`.
- Verification on June 14, 2026: final restore succeeded; full solution build succeeded with 0 warnings and 0 errors; all 32 fast harness unit tests passed; the two playback-host desktop contract tests passed; root testing excluding only `DxgiCaptureTests` passed 34 tests with 0 failed/skipped. Direct CLI help succeeded, missing-settings execution returned exit code 3, and aggregate invalid settings/spec execution returned exit code 4 with all static failures before output creation.
- Real DXGI/OCR `validate` and `generate` were not run. The ignored repository-root `appsettings.json` is absent, so valid local `Ocr.ModelPath` and `Ocr.DictPath` values are unavailable. In addition, sandboxed Desktop Duplication returned `E_ACCESSDENIED`; an unsandboxed rerun was blocked pending explicit authorization because it can capture the live desktop. A real run therefore requires a local ignored `appsettings.json`, a manually authored `Fixtures/example-capture.generate.json`, and explicit authorization to capture the unobstructed interactive desktop.

## Phase 4 Implementation Notes

- Reviewed and classified all 34 frame-transition windows found across the video's 650 decoded frames. Exact PTS evidence was used to separate character edits from selection changes and caret blinking, and to tighten stable checkpoint placement and timing tolerances.
- Tightened `Fixtures/example-capture.generate.json` for the native `1574x866`, approximately 21-second sample video to 15 seek-stable checkpoints and 16 reviewed reference regions. It now covers exact character-entry and deletion states from `100 / 1` through `NULL / ABC`, plus the menu and blank-center crops.
- Direct decoding confirms a short `100 / 1234` state beginning near `9.900 s`, but WPF `MediaElement` seeks around that interval rendered `123` or `1235` rather than `1234`. The state is retained as transition evidence for continuous playback and intentionally excluded from the seek-based fixture.
- Clean validation and full generation succeeded through WPF playback, MagicOnion, HDR DXGI Desktop Duplication, TensorRT OCR, and draft artifact creation on June 15, 2026. Native TensorRT dependencies were supplied process-locally from `runtime-deps`; the ignored local OCR timeout was raised to 120 seconds because first inference profile preparation took about 53 seconds.
- The final reviewed draft is under `TestResults/DesktopIntegration/example-capture-tightened-final/`. All 16 PNGs were visually checked and OCR proposals were manually corrected to the visible text. Narrow transient states use evidence-based similarity overrides from `0.60` to `0.85`; stable states retain the default threshold.
- The visually empty `blank-center/blank` crop produced the low-confidence false positive `EP` (mean character confidence `0.498`). The approved expected text is empty; this repeatable model behavior is documented as an explicit fixture exception.
- Added the standalone dependency-free `.NET 9` `MHookGpuScreenCap.FrameTransitions` authoring utility. It uses `ffprobe` frame PTS metadata and `ffmpeg` cropped grayscale decoding, exports CSV/PNGs, and found 34 candidate transition windows across all 650 frames with the tuned sample-video settings. Direct-decoding output remains inspection-only and is not an approved fixture baseline.
- Verification on June 15, 2026: the final spec/draft/reference consistency check passed for 15 checkpoints and 16 region groups; the complete solution built with 0 warnings and 0 errors; all 35 current tests passed (32 fast unit, 2 playback-host contract, and 1 real DXGI capture test). The clean real-pipeline validation and generation runs described above also passed.
- User approval was received on June 15, 2026 for the timestamps, rectangles, expected text, 16 reference PNGs, similarity overrides, `1234` transition-only exclusion, and blank-checkpoint exception. The reviewed draft was promoted to `Fixtures/example-capture.expected.json` and `Fixtures/references/`. Phase 4 is complete; Phase 5 remains untouched.

## Progress Tracker

Keep this section synchronized with actual repository work. A phase may be marked complete only after its build and applicable tests pass and the user approves it.

| Phase | Status | Build and Test Evidence | User Approval | Commit |
| --- | --- | --- | --- | --- |
| 1. Foundations | Complete | Restore succeeded; full solution build: 0 warnings/errors; root test: 10 passed, 0 failed, 0 skipped | Approved | `208bf68` |
| 2. Host and capture | Complete | Restore succeeded; full build 0 warnings/errors; root test 21 passed, 0 failed, 0 skipped, including real HDR DXGI capture | Approved | `a26fe0b` |
| 3. Fixture tooling | Complete | Restore succeeded; full build 0 warnings/errors; 32 unit + 2 host contract tests passed; real DXGI/OCR run blocked by missing local OCR settings and live-desktop authorization | Approved | `b809a07` |
| 4. Fixture approval gate | Complete | Exact PTS review complete; approved 15-checkpoint/16-reference fixture validated and generated through real WPF/DXGI/TensorRT pipeline; build and applicable tests passed | Approved | This commit |
| 5. OCR checkpoint tests | Not started | Not run | Pending | Pending |
| 6. Continuous playback | Not started | Not run | Pending | Pending |
| 7. Hardening | Not started | Not run | Pending | Pending |

Allowed phase statuses are `Not started`, `In progress`, `Verification blocked`, `Awaiting approval`, and `Complete`.

## Decision Log

The following questions were resolved during design review.

1. **External media player or controlled host?**
   Use a dedicated controlled test window. A real-player test may be added later as an optional smoke test.

2. **How are OCR assets supplied?**
   Pass `ModelPath`, `DictPath`, and `MaxThreads` through `appsettings.json`.

3. **Should machine-specific settings be committed?**
   No. Ignore `appsettings.json` and commit `appsettings.example.json`.

4. **Exact checkpoints or continuous timing as the primary assertion?**
   Use seeked, paused checkpoints as the primary suite and a looser continuous smoke test.

5. **How strict is text matching?**
   Normalize text and use fuzzy ordered matching with a default `0.90` threshold.

6. **Where do expected timestamps and text live?**
   In a committed expectation manifest.

7. **How is the capture rectangle established?**
   The host reports its physical content rectangle; rendering is native-size and borderless.

8. **Do desktop tests require explicit opt-in?**
   No. They run during ordinary `dotnet test`.

9. **What happens when prerequisites are missing?**
   Fail immediately with a precise prerequisite error.

10. **Which test framework and concurrency model?**
    xUnit with serialized desktop integration tests.

11. **Fresh infrastructure per checkpoint?**
    No. Share OCR/capture/host infrastructure and independently seek each checkpoint.

12. **Validate content timing, pipeline latency, or both?**
    Both, with a default `2,000 ms` latency ceiling.

13. **Which playback technology?**
    WPF `MediaElement` targeting `net9.0-windows`.

14. **Host in-process or separate process?**
    Separate process.

15. **Include expectation-generation tooling?**
    Yes, producing drafts that require manual approval.

16. **How are DPI and monitor coordinates handled?**
    Use per-monitor DPI awareness, physical pixels, and single-output enforcement.

17. **Improve production output selection now?**
    No. Continue selecting the first hardware adapter and first output; fix this later.

18. **Validate that the host lies inside the captured output?**
    Yes.

19. **Which artifacts are retained?**
    Per-checkpoint JSON always; PNG captures and diffs on failure or generation runs.

20. **Only full-pipeline tests or narrower layers too?**
    Include host contract, capture-only, and full-pipeline layers.

21. **How is capture-only correctness established?**
    Perceptual comparison against approved reference crops.

22. **How is the sample video stored?**
    Commit the small MP4 directly to Git.

23. **Add CI configuration now?**
    No.

24. **One scenario or separate checkpoint cases?**
    Separate checkpoint theory cases plus one continuous smoke test.

25. **Timeout and cleanup strategy?**
    Stage-specific timeouts with forced process cleanup.

26. **May tests control the visible desktop region?**
    Yes; users should not interact with that region during execution.

27. **How is a seeked frame known to be visible?**
    Wait for two consecutive perceptually matching captured frames after seek readiness.

28. **How are multiple expected text lines handled?**
    One capture region per expected line.

29. **How are line coordinates represented?**
    As video-relative native pixel rectangles.

30. **Should generation discover line rectangles automatically?**
    No. Define line rectangles manually.

31. **How is continuous timing judged?**
    Poll every `100 ms` with a default `+-500 ms` transition tolerance.

32. **Where does manifest generation live?**
    In a separate `MHookGpuScreenCap.TestTools` CLI.

33. **How are settings and expectations separated?**
    Machine settings stay in local configuration; content expectations stay in committed fixtures.

34. **Add a solution and root command?**
    Yes. Root-level `dotnet test` is the documented entry point.

35. **Allow video scaling?**
    No. Require native 1:1 rendering initially.

36. **Add a production fresh-frame API?**
    No.

37. **Where does fresh-frame polling live?**
    Entirely in test-only helpers using `GetFrame` and `FrameId`.

38. **Does OCR confidence affect pass/fail?**
    It is diagnostic by default and optionally assertable per manifest.

39. **Validate all configuration before launching the host?**
    Yes, and aggregate static validation errors.

40. **How do runner and host communicate?**
    Through a loopback-only gRPC endpoint implemented with Cysharp MagicOnion. A shared C# service interface defines unary RPC operations and MessagePack-compatible DTOs; process stdout and stderr remain diagnostic-only.

41. **What constitutes host readiness?**
    Loaded window, opened media, known dimensions, verified rectangle, rendered frame, foreground state, and paused requested position.

42. **Stop after the first line mismatch?**
    No. Aggregate all region failures for a checkpoint.

43. **What image thresholds are used initially?**
    Hamming distance `<= 6` and SSIM `>= 0.95`, both required.

44. **How are initial checkpoints selected?**
    Cover each distinct text state and transition, including a blank checkpoint.

45. **How strict are blank checkpoints?**
    Initially require no normalized OCR characters.

46. **Does the continuous test assert every transition?**
    No. Assert a reduced set of milestone transitions.

47. **Should tests alter power settings?**
    No.

48. **Should occlusion be detected proactively?**
    Yes, using foreground, rectangle, and overlapping-window checks.

49. **How is HDR handled?**
    Permit HDR and SDR. Record the selected output color space for diagnostics and validate capture/reference behavior through the same active desktop path used by OCR.

50. **Should tests force a display resolution?**
    No. Validate only that native content fits.

51. **Should playback audio be disabled?**
    Yes.

52. **Pin SDK and packages?**
    Yes.

53. **Collect environment metadata?**
    Yes.

54. **Assert expected OCR asset hashes?**
    No. Record hashes only.

55. **Version the manifest schema?**
    Yes, beginning at version 1.

56. **Use a shared harness library?**
    Yes.

57. **Make test infrastructure packable?**
    No.

58. **One host per assembly or collection?**
    One assembly-wide host and shared desktop fixture.

59. **Expose production output metadata?**
    No. Inspect DXGI independently in test code.

60. **How is local settings discovery ordered?**
    Environment override, test assembly directory, then repository root.

61. **Put current machine paths in the example settings?**
    No. Use placeholders.

62. **How are successful artifacts retained?**
    Keep only the latest successful run; preserve failures.

63. **Run artifact cleanup automatically?**
    Yes, strictly scoped to the desktop integration artifact directory.

64. **Propagate cancellation throughout?**
    Yes, with independent bounded cleanup.

65. **Retry OCR mismatches?**
    No automatic correctness retries.

66. **Support targeted checkpoint regeneration?**
    Yes, into separate draft output.

67. **Include a validation-only command?**
    Yes.

68. **Use a full generic host and dependency injection?**
    Use explicit construction for harness components. The WPF process uses only the minimal ASP.NET Core hosting infrastructure needed by MagicOnion and Kestrel; it does not turn the wider harness into a generic-host/DI design.

69. **Add ordinary unit tests for harness code?**
    Yes, in a separate fast test project/collection.

70. **Skip unsupported non-Windows environments?**
    No. Fail with a platform prerequisite error.

71. **Show host controls, borders, or overlays?**
    No. Use a clean video-only surface.

72. **How is the host positioned?**
    Fixed configurable physical coordinates, with `(0, 0)` in the example.

73. **Detect or manipulate the taskbar?**
    No. Ignore taskbar-specific detection.

74. **Keep the host topmost?**
    Yes.

75. **Read fixture assets from the repository directly?**
    No. Copy them to test output.

76. **How is the host executable located?**
    Build and copy it beside the test output in a known subdirectory.

77. **Does the smoke test play the whole video?**
    Yes.

78. **Produce a run-level machine-readable summary?**
    No.

79. **Which logging framework?**
    Serilog.

80. **Log absolute local asset paths routinely?**
    No. Redact to filenames except for relevant file-access failures.

81. **What text normalization is applied?**
    Trim, collapse whitespace, lowercase invariantly, Unicode Form KC, and normalize quotes/dashes while preserving punctuation and digits.

82. **Which fuzzy similarity metric?**
    Normalized Levenshtein similarity.

83. **How are multiple OCR results in one line region handled?**
    Remove blanks and join results in returned order with one space.

84. **How are checkpoint tests named?**
    Manifest-driven IDs and timestamps in xUnit theory display names.

85. **When is the manifest parsed?**
    Guarded parsing during discovery and complete validation during execution.

86. **How is shared fixture initialization failure reported?**
    Through a centralized prerequisite test with concise dependent failures.

87. **Does the generator use direct video decoding?**
    No. It uses the same real WPF, DXGI, and OCR path as tests.

88. **Which reference image format?**
    Lossless PNG.

89. **What is the implementation order?**
    Foundations first, then host/capture, fixture tooling, an explicit user-reviewed real-fixture generation gate, OCR checkpoint tests, continuous smoke testing, and finally unit tests and documentation.

90. **What gate applies between implementation phases?**
    After each phase, build the complete solution and run all applicable tests, fix failures, synchronize this plan with actual progress, update `README.md` for user-facing workflow changes, and only then ask the user whether they are happy with the changes and want to commit. Do not proceed to the next phase without user approval.

91. **Should host control use process stdin/stdout or gRPC?**
    Use gRPC through Cysharp MagicOnion. Bind the host service to loopback only, share service contracts in C#, propagate deadlines and cancellation through RPC calls, and keep process output exclusively for diagnostics.

92. **How should the WPF test host log?**
    Configure Serilog from `appsettings.json` with console and file sinks. Resolve `../logoutput/log-latest.txt` from the host executable directory, rotate an existing latest log to a timestamped `.old` file at startup, override the configured file path with the resolved absolute path, flush every second, enrich with log context, machine name, and thread ID, and close the logger during shutdown. The stable latest-log path must always be reported with test failure diagnostics.

93. **When should `TestTools` generation be implemented and handed to the user?**
    Implement it immediately after the WPF host and capture layer, before checkpoint assertion tests. After the tool builds and its applicable tests pass, stop and tell the user it is ready, provide exact `validate`, full-generation, and targeted-generation commands plus draft output paths, and ask the user to generate or authorize generation of a real manifest. Do not proceed until the user approves the generated manifest and PNG references.
