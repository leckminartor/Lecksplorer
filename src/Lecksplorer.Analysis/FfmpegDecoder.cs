using System.Diagnostics;

namespace Lecksplorer.Analysis;

public sealed record DecodedAudio(float[] Samples, int SampleRate)
{
    public TimeSpan Duration => TimeSpan.FromSeconds((double)Samples.Length / SampleRate);
}

/// <summary>Decodes any supported format to mono 22.05 kHz float PCM through ffmpeg.</summary>
public sealed class FfmpegDecoder
{
    public const int AnalysisSampleRate = 22050;
    public double MaxSeconds { get; init; } = 300;

    public static string? FindFfmpeg()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        if (File.Exists(local)) return local;
        local = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(local)) return local;

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    public async Task<DecodedAudio> DecodeAsync(string file, CancellationToken ct)
    {
        var ffmpeg = FindFfmpeg() ?? throw new FileNotFoundException(
            "ffmpeg.exe was not found. Place it in the tools folder or add it to PATH.");

        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in new[]
                 {
                     "-hide_banner", "-loglevel", "error", "-nostdin", "-i", file,
                     "-vn", "-ac", "1", "-ar", AnalysisSampleRate.ToString(),
                     "-t", MaxSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
                     "-f", "f32le", "-acodec", "pcm_f32le", "pipe:1"
                 })
            psi.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = psi };
        if (!process.Start()) throw new InvalidOperationException("Could not start ffmpeg.");

        var errorTask = process.StandardError.ReadToEndAsync(ct);
        using var buffer = new MemoryStream();
        var copyTask = process.StandardOutput.BaseStream.CopyToAsync(buffer, ct);

        try
        {
            await Task.WhenAll(copyTask, process.WaitForExitAsync(ct));
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        var error = await errorTask;
        if (process.ExitCode != 0)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                ? $"ffmpeg failed with code {process.ExitCode}."
                : error.Trim());

        var bytes = buffer.ToArray();
        var samples = new float[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * 4);
        if (samples.Length == 0) throw new InvalidDataException("The decoder returned no audio.");
        return new DecodedAudio(samples, AnalysisSampleRate);
    }

    private static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
    }
}
