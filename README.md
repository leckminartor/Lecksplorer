# Lecksplorer

[![CI](https://github.com/leckminartor/Lecksplorer/actions/workflows/ci.yml/badge.svg)](https://github.com/leckminartor/Lecksplorer/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/leckminartor/Lecksplorer?include_prereleases)](https://github.com/leckminartor/Lecksplorer/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-lightgrey.svg)](#requirements)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4.svg)](https://dotnet.microsoft.com/)
[![Donate](https://img.shields.io/badge/Donate-PayPal-00457C?logo=paypal&logoColor=white)](https://paypal.me/klausminator)

BPM and key analyzer for DJs and musicians. Lecksplorer is a Windows desktop app
(.NET 8, WPF) by DJ LECK. It reads audio files, calculates tempo and musical key,
writes the values to tags, and plays tracks.

## Table of contents

- [Features](#features)
- [Download](#download)
- [Requirements](#requirements)
- [AI tempo check (optional)](#ai-tempo-check-optional)
- [Build from source](#build-from-source)
- [Tests](#tests)
- [Versioning and updates](#versioning-and-updates)
- [Repository layout](#repository-layout)
- [Contributing and security](#contributing-and-security)
- [Licenses](#licenses)
- [Support](#support)

## Features

- BPM detection from audio, with 30-second window analysis, an octave check and a
  beat-grid refinement. Long intros do not hide the main tempo.
- Musical key detection with Classic, Open Key and Camelot/Lancelot notation.
- Optional AI tempo check with the Beat This! model (runs locally, see below).
- Read and write tags (BPM, key, comment), also for WAV, MP3, FLAC, M4A and other
  formats supported by TagLib#.
- Built-in playback, file properties, CSV export, iTunes library refresh, drag
  and drop, Explorer context menu.
- Interface in English, German and Russian.

## Download

Get the latest version from the
[Releases page](https://github.com/leckminartor/Lecksplorer/releases).

- **Installer**: download `Lecksplorer-Setup.exe` and run it. The installer
  needs no administrator rights. It installs the app for the current user.
- **Portable**: download `Lecksplorer-win-x64.zip`, extract it and run
  `Lecksplorer.exe`.

Both packages include all needed files (self-contained), so you do not need to
install the .NET runtime or FFmpeg.

The executables are not code-signed. Windows SmartScreen may show a warning on
first start. Code signing is optional.

### Requirements

- Windows 10 or 11, x64.
- A source build needs the .NET 8 Desktop Runtime (or use
  `tools/publish.ps1 -SelfContained`).
- FFmpeg: official releases include `ffmpeg.exe` in the `tools` folder.
  Otherwise put `ffmpeg.exe` in `tools` or add it to `PATH`.

## AI tempo check (optional)

The setting **Settings > Performance > Use the AI tempo check (Beat This!) when
confidence is low** is off by default.

- The regular detector always runs first. Only a low-confidence result asks the
  AI for a second opinion.
- If the AI result and the regular result differ by a factor of two, the
  low-frequency beat grid decides.
- The AI model is the Beat This! model by JKU Linz, running locally through ONNX
  Runtime.
- The two model files (`logmel.onnx` and `beat_this_final0.onnx`, about 88 MB)
  ship with the app in the `models` folder. The AI check works offline from the
  first use. Audio files are never uploaded.
- Lecksplorer looks for the models first in the `models` folder next to the
  application, then in `%LOCALAPPDATA%\Lecksplorer\Models`. If a file is
  missing or damaged, it downloads the file from
  https://huggingface.co/ossia-music/beat-this-onnx and checks its SHA-256 hash.
- If the download or the model fails, Lecksplorer keeps the regular result.

## Build from source

You need the .NET 8 SDK.

```powershell
dotnet build Lecksplorer.sln -c Release
```

Publish the app:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/publish.ps1
```

The script writes `publish/Lecksplorer/` and `publish/Lecksplorer-win-x64.zip`.
It copies `ffmpeg.exe` from `PATH` into the package (or put `ffmpeg.exe` in the
`tools` folder), copies `LICENSE`, `THIRD-PARTY-NOTICES.txt` and the `licenses/`
folder, and puts the AI model files in the package's `models/` folder. If the
model files are not in `models/`, the script copies them from the local cache
or downloads them from Hugging Face.

Add `-SelfContained` to include the .NET runtime in the package.

Build the installer (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```powershell
iscc installer\Lecksplorer.iss
```

The installer reads `publish\Lecksplorer` and writes
`publish\Lecksplorer-Setup.exe`.

Push a tag `v1.0.0` to run the release workflow. It builds the self-contained
zip and the installer and attaches both to a GitHub release.

## Tests

```powershell
dotnet test tests/Lecksplorer.Tests/Lecksplorer.Tests.csproj --logger "console;verbosity=detailed"
```

- The first run downloads the AI model (about 88 MB) because the integration
  test uses the real model. Later runs use the cached files.
- Tests that use FFmpeg are skipped when `ffmpeg.exe` is not found.
- `TempoAccuracyTests` prints a before/after error table for the BPM detector.
  `AiTempoTests` prints the model results and the octave tie-break results.
- The headless self-test is available in the built app:
  `Lecksplorer.exe --selftest`.

## Versioning and updates

Every change to the app increases the version number (semantic versioning).

- The version is set in `src/Lecksplorer.App/Lecksplorer.App.csproj`
  (`<Version>`). The About windows and the update check use this value.
- `installer/Lecksplorer.iss` (`#define AppVersion`) must have the same value.
- Add an entry to `CHANGELOG.md`, commit, push a tag `vX.Y.Z` and the release
  workflow creates the release.
- The update check is off unless `UpdateUrl` in `settings.json` is set to a JSON
  file like `{"version":"1.0.2","url":"https://example.com/download"}`. There is
  no UI field for this URL.

## Repository layout

- `src/Lecksplorer.App`: WPF user interface.
- `src/Lecksplorer.Analysis`: BPM, key and AI tempo analysis, FFmpeg decoder.
- `src/Lecksplorer.Core`: models, settings, CSV export, file scanner, updater.
- `src/Lecksplorer.Tags`: tag reading and writing (TagLib#).
- `src/Lecksplorer.Player`: audio playback.
- `tests/Lecksplorer.Tests`: xUnit tests.
- `tools/`: publish script and icon script.
- `installer/`: Inno Setup script.
- `models/`: AI model files used for release packages (model binaries are not
  in git; the publish script downloads them if they are missing).
- `publish/`: build output (not in git; attached to releases).

## Contributing and security

- Read [CONTRIBUTING.md](CONTRIBUTING.md) before you open a pull request.
- Report security problems privately, see [SECURITY.md](SECURITY.md).
- This project follows the [Code of Conduct](CODE_OF_CONDUCT.md).
- See [CHANGELOG.md](CHANGELOG.md) for release notes.

## Licenses

- Lecksplorer source code: MIT License, see `LICENSE`.
- Third-party components: see `THIRD-PARTY-NOTICES.txt` and `licenses/`.
- FFmpeg: the `ffmpeg.exe` bundled in official releases is the gyan.dev full
  build, which is licensed under the GNU General Public License version 3
  (`licenses/GPL-3.0.txt`). Lecksplorer starts it as a separate program. If you
  replace it with an LGPL build of FFmpeg, that build's license applies.
- AI model files (`models/logmel.onnx`, `models/beat_this_final0.onnx`):
  Beat This! model weights by JKU Linz and the ONNX export by ossia-music,
  both MIT License. The license texts are in `licenses/Beat-This-LICENSE.txt`
  and `licenses/beat-this-onnx-LICENSE.txt`.

## Support

Lecksplorer is free. If you like it, you can support development with a small
donation:

[![Donate with PayPal](https://img.shields.io/badge/Donate-PayPal-00457C?logo=paypal&logoColor=white)](https://paypal.me/klausminator)

Thank you!
