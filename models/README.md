# AI model files

This folder holds the Beat This! ONNX model files for release packages:

- `logmel.onnx`
- `beat_this_final0.onnx`

The files are not in git (about 88 MB). `tools/publish.ps1` copies them from the
local cache or downloads them from
https://huggingface.co/ossia-music/beat-this-onnx and checks the SHA-256 hashes
defined in `src/Lecksplorer.Analysis/BeatThisModel.cs`.

The model is licensed under the MIT License. See `licenses/Beat-This-LICENSE.txt`
and `licenses/beat-this-onnx-LICENSE.txt`.
