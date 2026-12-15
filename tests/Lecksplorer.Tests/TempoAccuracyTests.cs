using Lecksplorer.Analysis;
using Xunit.Abstractions;

namespace Lecksplorer.Tests;

public class TempoAccuracyTests
{
    private readonly ITestOutputHelper _output;

    public TempoAccuracyTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void MultiWindow_Detector_Has_Lower_Error_Than_Legacy()
    {
        var cases = BuildCases();
        var legacy = new LegacyBpmDetector();
        var improved = new BpmDetector();
        var rows = new List<ResultRow>();
        var legacyTotal = 0.0;
        var improvedTotal = 0.0;
        var legacyOctaveErrors = 0;
        var improvedOctaveErrors = 0;

        foreach (var item in cases)
        {
            // The old app decoded only the first 120 seconds. Keep that limit in
            // the "before" run so the long-intro case measures the real change.
            var legacyBpm = legacy.Detect(OldDecodeWindow(item.Audio), TestAudio.Rate, 30, 250).Bpm;
            var improvedBpm = improved.Detect(item.Audio, TestAudio.Rate, 30, 250).Bpm;

            var legacyError = Math.Abs(legacyBpm - item.ExpectedBpm);
            var improvedError = Math.Abs(improvedBpm - item.ExpectedBpm);
            if (IsOctaveError(legacyBpm, item.ExpectedBpm)) legacyOctaveErrors++;
            if (IsOctaveError(improvedBpm, item.ExpectedBpm)) improvedOctaveErrors++;
            legacyTotal += legacyError;
            improvedTotal += improvedError;

            rows.Add(new ResultRow(item.Name, item.ExpectedBpm, legacyBpm, legacyError,
                improvedBpm, improvedError));
        }

        _output.WriteLine("case | expected | before | error | after | error");
        foreach (var row in rows)
        {
            _output.WriteLine(
                $"{row.Name} | {row.ExpectedBpm:0.#} | {row.LegacyBpm:0.#} | {row.LegacyError:0.#} | " +
                $"{row.ImprovedBpm:0.#} | {row.ImprovedError:0.#}");
        }
        _output.WriteLine($"total absolute BPM error: before {legacyTotal:0.#}, after {improvedTotal:0.#}");
        _output.WriteLine($"half/double errors: before {legacyOctaveErrors}, after {improvedOctaveErrors}");

        Assert.True(improvedTotal < legacyTotal,
            $"Expected lower total error. Before {legacyTotal:0.#}, after {improvedTotal:0.#}.");
        Assert.True(improvedOctaveErrors <= legacyOctaveErrors,
            $"Expected no more octave errors. Before {legacyOctaveErrors}, after {improvedOctaveErrors}.");
    }

    [Fact]
    public void Detector_Finds_Tempo_After_Long_Intro()
    {
        var audio = TestAudio.BackbeatTrack(128, bodySeconds: 40, introSeconds: 140,
            introBpm: 60, introGain: 0.30);
        var result = new BpmDetector().Detect(audio, TestAudio.Rate, 30, 250);
        _output.WriteLine($"long intro: expected 128, got {result.Bpm:0.#} (confidence {result.Confidence:0.00})");
        Assert.InRange(result.Bpm, 126, 130);
    }

    [Fact]
    public void Decoder_Reads_Enough_For_Long_Intros()
    {
        Assert.True(new FfmpegDecoder().MaxSeconds >= 300);
    }

    private static List<TempoCase> BuildCases() => new()
    {
        new("slow 70", 70, TestAudio.ClickTrack(70)),
        new("house 124", 124, TestAudio.BackbeatTrack(124)),
        new("fast 174", 174, TestAudio.ClickTrack(174)),
        new("120 with offbeat hats", 120, TestAudio.BackbeatTrack(120, offbeatHats: true)),
        new("100 with offbeat hats", 100, TestAudio.BackbeatTrack(100, offbeatHats: true)),
        new("90 with offbeat hats", 90, TestAudio.BackbeatTrack(90, offbeatHats: true)),
        new("140 with offbeat hats", 140, TestAudio.BackbeatTrack(140, offbeatHats: true)),
        new("160 with offbeat hats", 160, TestAudio.BackbeatTrack(160, offbeatHats: true)),
        new("long intro 140s then 128", 128,
            TestAudio.BackbeatTrack(128, bodySeconds: 40, introSeconds: 140,
                introBpm: 60, introGain: 0.30))
    };

    private static float[] OldDecodeWindow(float[] audio)
    {
        var limit = TestAudio.Rate * 120;
        return audio.Length <= limit ? audio : audio[..limit];
    }

    private static bool IsOctaveError(double detected, double expected)
    {
        if (detected <= 0 || expected <= 0) return false;
        var ratio = detected / expected;
        return Math.Abs(ratio - 2.0) < 0.04 || Math.Abs(ratio - 0.5) < 0.02;
    }

    private sealed record TempoCase(string Name, double ExpectedBpm, float[] Audio);
    private sealed record ResultRow(string Name, double ExpectedBpm, double LegacyBpm,
        double LegacyError, double ImprovedBpm, double ImprovedError);
}
