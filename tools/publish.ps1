param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "publish\Lecksplorer"

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Path $out | Out-Null

$args = @(
    "publish", (Join-Path $root "src\Lecksplorer.App\Lecksplorer.App.csproj"),
    "-c", $Configuration, "-r", $Runtime,
    "-o", $out
)
if ($SelfContained) { $args += @("--self-contained", "true") }
else { $args += @("--self-contained", "false") }

& dotnet @args
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if ($ffmpeg) {
    $tools = Join-Path $out "tools"
    New-Item -ItemType Directory -Path $tools -Force | Out-Null
    Copy-Item $ffmpeg (Join-Path $tools "ffmpeg.exe")
    Write-Output "Bundled ffmpeg: $ffmpeg"
} else {
    Write-Warning "ffmpeg.exe was not found on PATH. Put it in the tools folder before shipping."
}

Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.txt") $out -Force
Copy-Item (Join-Path $root "LICENSE") $out -Force
$licenses = Join-Path $root "licenses"
if (Test-Path $licenses) { Copy-Item $licenses (Join-Path $out "licenses") -Recurse -Force }

# Ship the AI model files with the app. Reuse the cache or download if missing.
$models = Join-Path $root "models"
$outModels = Join-Path $out "models"
New-Item -ItemType Directory -Path $models -Force | Out-Null
New-Item -ItemType Directory -Path $outModels -Force | Out-Null
$modelFiles = @(
    @{ Name = "logmel.onnx"; Url = "https://huggingface.co/ossia-music/beat-this-onnx/resolve/main/logmel.onnx" },
    @{ Name = "beat_this_final0.onnx"; Url = "https://huggingface.co/ossia-music/beat-this-onnx/resolve/main/beat_this_final0.onnx" }
)
foreach ($m in $modelFiles) {
    $source = Join-Path $models $m.Name
    if (-not (Test-Path $source)) {
        $cached = Join-Path $env:LOCALAPPDATA "Lecksplorer\Models\$($m.Name)"
        if (Test-Path $cached) {
            Copy-Item $cached $source -Force
        } else {
            Write-Output "Downloading AI model $($m.Name)..."
            Invoke-WebRequest -Uri $m.Url -OutFile $source -UseBasicParsing
        }
    }
    Copy-Item $source (Join-Path $outModels $m.Name) -Force
}

$zip = Join-Path $root "publish\Lecksplorer-$Runtime.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $out "*") -DestinationPath $zip
Write-Output "Published: $out"
Write-Output "Archive:   $zip"
