using Lecksplorer.Analysis;

namespace Lecksplorer.Tests;

public class EndToEndTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lecksplorer-e2e-" + Guid.NewGuid().ToString("N"));

    public EndToEndTests() => Directory.CreateDirectory(_dir);

    [Fact]
    public async Task Ffmpeg_Decoder_Reads_Mp3()
    {
        if (FfmpegDecoder.FindFfmpeg() is null) return;
        var wav = Path.Combine(_dir, "tone.wav");
        WriteWav(wav, TestAudio.ClickTrack(128, 12));
        var mp3 = Path.Combine(_dir, "tone.mp3");
        Convert(wav, mp3, "libmp3lame");

        var decoded = await new FfmpegDecoder().DecodeAsync(mp3, CancellationToken.None);
        Assert.Equal(FfmpegDecoder.AnalysisSampleRate, decoded.SampleRate);
        Assert.True(decoded.Samples.Length > FfmpegDecoder.AnalysisSampleRate * 10);
    }

    [Fact]
    public async Task Analyzer_Finds_Tempo_In_Encoded_File()
    {
        if (FfmpegDecoder.FindFfmpeg() is null) return;
        var wav = Path.Combine(_dir, "clicks.wav");
        WriteWav(wav, TestAudio.ClickTrack(128, 20));
        var mp3 = Path.Combine(_dir, "clicks.mp3");
        Convert(wav, mp3, "libmp3lame");

        var result = await new AudioAnalyzer().AnalyzeAsync(mp3,
            new AnalysisOptions(true, true, 30, 250), CancellationToken.None);
        Assert.NotNull(result.Bpm);
        Assert.InRange(result.Bpm!.Value, 126.5, 129.5);
        Assert.NotNull(result.Key);
    }

    private static void WriteWav(string path, float[] samples)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        var dataSize = samples.Length * 2;
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + dataSize);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(TestAudio.Rate);
        writer.Write(TestAudio.Rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8.ToArray());
        writer.Write(dataSize);
        foreach (var sample in samples)
            writer.Write((short)Math.Clamp(sample * 32767, -32768, 32767));
    }

    private static void Convert(string input, string output, string codec)
    {
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = FfmpegDecoder.FindFfmpeg()!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var arg in new[] { "-hide_banner", "-loglevel", "error", "-y", "-i", input, "-c:a", codec, output })
            psi.ArgumentList.Add(arg);
        using var p = System.Diagnostics.Process.Start(psi)!;
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, error);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }
}
