# ScreenCapHelper

ScreenCapHelper is an isolated .NET 9 WPF utility for selecting a screen region and copying monitor-local physical-pixel coordinates as compact JSON. The capture workflow is planned but not implemented yet.

## Current Status

Phases 1 and 2 are complete and approved. The application does not implement a window or capture workflow yet.

Verification on 2026-06-14 passed in both Debug and Release: each build completed with 0 warnings and 0 errors, and each test run reported 25 passed, 0 failed, and 0 skipped.

## Implemented Domain Contracts

- Selection coordinates use monitor-local integer physical pixels and half-open endpoints.
- Drag endpoints are clamped to the monitor bounds and all four drag directions normalize to positive dimensions.
- Every nonzero rectangle is accepted, including `1 x 1`; zero width or height is rejected.
- DPI conversion handles horizontal and vertical scale factors independently.
- Selection JSON is serialized as lowercase compact text in `x`, `y`, `width`, `height` order with no trailing newline.
- Clipboard retry behavior is deterministic and testable through injected write and delay operations. Real clipboard access is deferred to Phase 7.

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
