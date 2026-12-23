# Changelog

All notable changes to Lecksplorer are listed in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.4] - 2026-12-23

### Changed

- Dependency maintenance: xunit.runner.visualstudio 2.5.3 → 4.0.2
  (test runner update from Dependabot #8).

## [1.0.3] - 2026-12-21

### Changed

- NAudio 2.2.1 → 2.4.0 (App and Player).

### Fixed

- The NAudio 2.4.0 bump had broken the `net8.0` build: `WaveOutEvent` from
  `NAudio.WinMM` no longer resolves against a platform-neutral TFM.
  `Lecksplorer.Player` now targets `net8.0-windows`, so the Windows audio
  asset is used again and playback keeps working.

## [1.0.2] - 2026-12-21

### Changed

- Dependency maintenance: xunit 2.5.3 → 2.9.3, Microsoft.NET.Test.Sdk 17.8.0 → 18.13.0,
  coverlet.collector 6.0.0 → 10.1.1 and Microsoft.ML.OnnxRuntime 1.27.0 → 1.32.0.
- CI actions: actions/checkout v4 → v7, actions/setup-dotnet v4 → v6.
- NAudio stays on 2.2.1 for now: the 2.4.0 bump broke the build (`WaveOutEvent`
  no longer resolves in `Lecksplorer.Player`); revisit with a player fix in a
  dedicated change.

## [1.0.1] - 2026-12-15

### Changed

- The version text in the About sections now comes from the app version.
- The version number must increase with every change. The rule is written down
  in `CONTRIBUTING.md`.

### Fixed

- The update check compared the update server version with the version of the
  core library instead of the app version.
- The release workflow now adds a `SHA256SUMS.txt` file to each release.

## [1.0.0] - 2026-12-15

First public release.

### Added

- BPM detection with 30-second window analysis, an octave check and a beat-grid
  refinement. Long intros do not hide the main tempo.
- Musical key detection with Classic, Open Key and Camelot/Lancelot notation.
- Optional local AI tempo check with the Beat This! model (ONNX Runtime). It
  runs only when the regular detector has low confidence, and it works offline.
- Tag reading and writing for BPM, key and comment in formats supported by
  TagLib# (MP3, FLAC, WAV, M4A and others).
- Playback, file properties, CSV export, iTunes library refresh, drag and drop
  and an Explorer context menu.
- Interface in English, German and Russian.
- Portable zip package, Inno Setup installer script and a publish script that
  bundles FFmpeg and the AI model files.
- GitHub Actions workflows for CI and releases.
- License texts and third-party notices, including Beat This! (MIT), ONNX
  Runtime (MIT) and FFmpeg (GPL v3).

[1.0.1]: https://github.com/leckminartor/Lecksplorer/releases/tag/v1.0.1
[1.0.0]: https://github.com/leckminartor/Lecksplorer/releases/tag/v1.0.0
