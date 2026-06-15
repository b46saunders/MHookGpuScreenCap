# Frame Transition Inspector

This standalone .NET 9 console app uses `ffprobe` frame PTS metadata and `ffmpeg` raw grayscale decoding to find pixel changes inside a native-video crop.

It is an authoring aid for locating exact content transitions. It does not replace the WPF -> DXGI fixture path and must not be used as the approved image baseline.

```powershell
dotnet run --project tools\MHookGpuScreenCap.FrameTransitions -- `
  --input .\example-capture.mp4 `
  --crop 10,50,320,50 `
  --pixel-threshold 8 `
  --changed-ratio 0.0005 `
  --mean-difference 0.03 `
  --csv .\TestResults\FrameTransitions\counter.csv `
  --export-dir .\TestResults\FrameTransitions\counter
```

`ffmpeg` and `ffprobe` are resolved from `PATH` by default. Use `--ffmpeg <path>` and `--ffprobe <path>` when needed.

The tool:

- Reads every video-frame presentation timestamp from `ffprobe`.
- Decodes the selected crop as raw grayscale frames.
- Compares each frame with its predecessor.
- Groups nearby changed frames into transition windows.
- Optionally writes CSV and a PNG from the start of each window.

Tune thin-font or caret-heavy content with `--pixel-threshold`, `--changed-ratio`, `--mean-difference`, and `--merge-gap-ms`. Exported PNGs must be reviewed to distinguish character edits from caret blinking.

Coordinates are direct decoded-video pixels. They may differ from WPF/DXGI fixture coordinates because the playback renderer can position or transform content differently. For `example-capture.mp4`, the decoded counter crop is approximately `10,50,320,50`, while the current DXGI fixture crop is `10,108,320,50`.
