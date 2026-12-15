using Lecksplorer.Analysis;
using Xunit.Abstractions;

namespace Lecksplorer.Tests;

public class AiTempoTests
{
    private readonly ITestOutputHelper _output;

    public AiTempoTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(70)]
    [InlineData(97)]
    [InlineData(124)]
    [InlineData(174)]
    public void TempoFromLogits_Uses_Beat_Spacing(double expected)
    {
        var logits = BuildBeatLogits(expected);
        var bpm = BeatThisTempoEstimator.TempoFromLogits(logits, 50, 30, 250);
        _output.WriteLine($"logits {expected} -> {bpm:0.##}");
        Assert.InRange(bpm, expected - 0.6, expected + 0.6);
    }

    [Fact]
    public void TempoFromLogits_Ignores_A_Missing_Beat()
    {
        var logits = BuildBeatLogits(120, skipEvery: 5);
        var bpm = BeatThisTempoEstimator.TempoFromLogits(logits, 50, 30, 250);
        _output.WriteLine($"logits 120 with every 5th beat missing -> {bpm:0.##}");
        Assert.InRange(bpm, 119, 121);
    }

    [Theory]
    [InlineData(100, 200)]
    [InlineData(100, 50)]
    [InlineData(120, 60)]
    [InlineData(120, 240)]
    [InlineData(128, 64)]
    [InlineData(128, 256)]
    public void Octave_Tie_Break_Uses_The_Beat_Grid(double expectedBpm, double aiBpm)
    {
        var audio = expectedBpm == 100
            ? TestAudio.BackbeatTrack(100, offbeatHats: true)
            : expectedBpm == 120
                ? TestAudio.BackbeatTrack(120, offbeatHats: true)
                : TestAudio.ClickTrack(128);
        var detector = new BpmDetector();
        var result = detector.Detect(audio, TestAudio.Rate, 30, 250);
        var merged = detector.CombineWithAi(result, aiBpm);
        _output.WriteLine(
            $"detector {result.Bpm:0.##} (confidence {result.Confidence:0.00}), AI {aiBpm:0.#} -> {merged:0.##}, expected {expectedBpm}");
        Assert.InRange(merged, expectedBpm - 1.5, expectedBpm + 1.5);
    }

    [Fact]
    public void CombineWithAi_Trusts_NonOctave_And_Keeps_Agreement()
    {
        var detector = new BpmDetector();
        var result = detector.Detect(TestAudio.BackbeatTrack(124), TestAudio.Rate, 30, 250);

        Assert.Equal(95, detector.CombineWithAi(result, 95));
        Assert.Equal(result.Bpm, detector.CombineWithAi(result, result.Bpm + 0.4));
    }

    [Fact]
    public async Task BeatThis_Model_Estimates_Bpm_On_Test_Tracks()
    {
        var estimator = new BeatThisTempoEstimator();
        var detector = new BpmDetector();
        var cases = new (string Name, double Expected, float[] Audio)[]
        {
            ("backbeat 124", 124, TestAudio.BackbeatTrack(124)),
            ("click 174", 174, TestAudio.ClickTrack(174)),
            ("offbeat hats 100", 100, TestAudio.BackbeatTrack(100, offbeatHats: true)),
            ("long intro 128", 128,
                TestAudio.BackbeatTrack(128, bodySeconds: 40, introSeconds: 140,
                    introBpm: 60, introGain: 0.30))
        };

        _output.WriteLine("case | expected | detector | confidence | AI | AI error");
        var totalError = 0.0;
        foreach (var item in cases)
        {
            var result = detector.Detect(item.Audio, TestAudio.Rate, 30, 250);
            var window = result.StrongestWindow
                         ?? (0, Math.Min(item.Audio.Length, TestAudio.Rate * 30));
            var aiBpm = await estimator.EstimateBpmAsync(item.Audio, window.Start, window.Length,
                TestAudio.Rate, 30, 250, CancellationToken.None);
            var error = Math.Abs(aiBpm - item.Expected);
            totalError += error;
            _output.WriteLine(
                $"{item.Name} | {item.Expected:0.#} | {result.Bpm:0.##} | {result.Confidence:0.00} | " +
                $"{aiBpm:0.##} | {error:0.##}");
            Assert.InRange(aiBpm, item.Expected * 0.98, item.Expected * 1.02);
        }
        _output.WriteLine($"total absolute AI BPM error: {totalError:0.##}");
        Assert.True(BeatThisModel.IsInstalled);
    }

    private static float[] BuildBeatLogits(double bpm, int seconds = 30, double fps = 50, int skipEvery = 0)
    {
        var frames = (int)(seconds * fps);
        var logits = new float[frames];
        Array.Fill(logits, -4f);
        var interval = 60.0 / bpm;
        var beatIndex = 0;
        for (var t = 0.5; t < seconds - 0.5; t += interval, beatIndex++)
        {
            if (skipEvery > 0 && beatIndex % skipEvery == skipEvery - 1) continue;
            var center = t * fps;
            var from = Math.Max(0, (int)Math.Floor(center - 4));
            var to = Math.Min(frames - 1, (int)Math.Ceiling(center + 4));
            for (var i = from; i <= to; i++)
            {
                var d = (i - center) / 0.6;
                logits[i] = Math.Max(logits[i], (float)(-4 + 8 * Math.Exp(-0.5 * d * d)));
            }
        }
        return logits;
    }
}
