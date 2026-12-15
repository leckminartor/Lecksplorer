using NAudio.Wave;
using Lecksplorer.Analysis;

namespace Lecksplorer.Player;

/// <summary>Playback for every format: ffmpeg decodes to a temporary WAV, NAudio plays it.</summary>
public sealed class AudioPlayer : IDisposable
{
    private WaveOutEvent? _output;
    private AudioFileReader? _reader;
    private string? _tempFile;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public event EventHandler? PlaybackStopped;
    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;
    public TimeSpan Duration => _reader?.TotalTime ?? TimeSpan.Zero;
    public TimeSpan Position
    {
        get => _reader?.CurrentTime ?? TimeSpan.Zero;
        set { if (_reader is not null) _reader.CurrentTime = Clamp(value); }
    }

    public async Task PlayAsync(string path, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            StopCore();
            var wav = await Task.Run(() => DecodeToWav(path, ct), ct).ConfigureAwait(false);
            if (ct.IsCancellationRequested) { TryDelete(wav); return; }
            _tempFile = wav;
            _reader = new AudioFileReader(wav);
            _output = new WaveOutEvent { DesiredLatency = 120 };
            _output.Init(_reader);
            _output.PlaybackStopped += (_, _) => PlaybackStopped?.Invoke(this, EventArgs.Empty);
            _output.Play();
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Pause()
    {
        if (_output?.PlaybackState == PlaybackState.Playing) _output.Pause();
    }

    public void Resume()
    {
        if (_output?.PlaybackState == PlaybackState.Paused) _output.Play();
    }

    public void Stop()
    {
        _gate.Wait();
        try { StopCore(); }
        finally { _gate.Release(); }
    }

    private void StopCore()
    {
        try { _output?.Stop(); } catch { }
        _output?.Dispose();
        _output = null;
        _reader?.Dispose();
        _reader = null;
        TryDelete(_tempFile);
        _tempFile = null;
    }

    private TimeSpan Clamp(TimeSpan value)
    {
        if (value < TimeSpan.Zero) return TimeSpan.Zero;
        if (value > Duration) return Duration;
        return value;
    }

    private static string DecodeToWav(string path, CancellationToken ct)
    {
        var ffmpeg = FfmpegDecoder.FindFfmpeg()
                     ?? throw new FileNotFoundException("ffmpeg.exe was not found.");
        var temp = Path.Combine(Path.GetTempPath(), "Lecksplorer", Guid.NewGuid().ToString("N") + ".wav");
        Directory.CreateDirectory(Path.GetDirectoryName(temp)!);

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var arg in new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-i", path, "-vn", "-ac", "2", "-ar", "44100", "-f", "wav", temp })
            psi.ArgumentList.Add(arg);

        using var process = System.Diagnostics.Process.Start(psi)
                            ?? throw new InvalidOperationException("Could not start ffmpeg.");
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 || !File.Exists(temp))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "Decode failed." : error.Trim());
        return temp;
    }

    private static void TryDelete(string? file)
    {
        if (file is null) return;
        try { File.Delete(file); } catch { }
    }

    public void Dispose()
    {
        Stop();
        _gate.Dispose();
    }
}
