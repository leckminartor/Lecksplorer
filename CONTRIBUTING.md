# Contributing to Lecksplorer

Thank you for your interest. Bug reports, ideas and pull requests are welcome.

## Report a bug or ask a question

- Use the [issue templates](https://github.com/leckminartor/Lecksplorer/issues/new/choose).
- Tell us the Lecksplorer version, the Windows version, the audio format and the
  steps that show the problem.
- Do not attach copyrighted audio files or private data.

## Build and test

You need the .NET 8 SDK on Windows.

```powershell
dotnet build Lecksplorer.sln -c Release
dotnet test tests/Lecksplorer.Tests/Lecksplorer.Tests.csproj --logger "console;verbosity=detailed"
```

- The first test run downloads the AI model (about 88 MB) from Hugging Face.
- Tests that use FFmpeg are skipped when `ffmpeg.exe` is not in `PATH`.
- `Lecksplorer.exe --selftest` runs a headless self-test of the built app.

## Pull requests

- Keep one change per pull request.
- Add or update tests when you change BPM, key or tempo logic.
- Follow the existing code style: .NET naming rules, nullable reference types
  enabled, no new NuGet packages without a reason.
- Do not commit build output, `publish/`, `ffmpeg.exe` or `models/*.onnx`.
  Releases ship these files.
- Update `README.md` and `CHANGELOG.md` when a user sees the change.
- Run the build and the tests before you open the pull request.

By sending a pull request you agree that your work is released under the
MIT License in `LICENSE`.
