using Lecksplorer.Analysis;
using Lecksplorer.Core.Models;

namespace Lecksplorer.App;

/// <summary>Headless checks used by the build: BPM/key detectors and the ffmpeg pipeline.</summary>
public static class SelfTest
{
    public static int Run()
    {
        var failed = 0;

        var clicks = BuildClickTrack(128, 30);
        var bpm = new BpmDetector().Detect(clicks, 22050, 30, 250);
        var bpmOk = Math.Abs(bpm.Bpm - 128) <= 1.5;
        Console.WriteLine($"BPM: expected 128, got {bpm.Bpm:0.##} (confidence {bpm.Confidence:0.00}) {(bpmOk ? "PASS" : "FAIL")}");
        if (!bpmOk) failed++;

        if (BeatThisModel.IsInstalled)
        {
            var aiBpm = new BeatThisTempoEstimator()
                .EstimateBpmAsync(clicks, 0, clicks.Length, 22050, 30, 250, CancellationToken.None)
                .GetAwaiter().GetResult();
            var aiOk = Math.Abs(aiBpm - 128) <= 1.5;
            Console.WriteLine($"AI BPM: expected 128, got {aiBpm:0.##} {(aiOk ? "PASS" : "FAIL")}");
            if (!aiOk) failed++;
        }

        var cMajor = BuildChordTrack(261.63, 329.63, 392.00, 130.81, 12);
        var keyC = new KeyDetector().Detect(cMajor, 22050);
        var keyCOk = keyC.Key.ClassicName == "C";
        Console.WriteLine($"KEY: expected C, got {keyC.Key.ClassicName} (confidence {keyC.Confidence:0.00}) {(keyCOk ? "PASS" : "FAIL")}");
        if (!keyCOk) failed++;

        var aMinor = BuildChordTrack(220.00, 261.63, 329.63, 110.00, 12);
        var keyA = new KeyDetector().Detect(aMinor, 22050);
        var keyAOk = keyA.Key.ClassicName == "Am";
        Console.WriteLine($"KEY: expected Am, got {keyA.Key.ClassicName} (confidence {keyA.Confidence:0.00}) {(keyAOk ? "PASS" : "FAIL")}");
        if (!keyAOk) failed++;

        var notation = new MusicalKey(9, KeyMode.Minor);
        var notationOk = notation.ToDisplay(KeyNotation.Classic) == "Am" &&
                         notation.ToDisplay(KeyNotation.OpenKey) == "1m" &&
                         notation.ToDisplay(KeyNotation.Lancelot) == "8A";
        Console.WriteLine($"NOTATION: {notation.ToDisplay(KeyNotation.OpenKey)} / {notation.ToDisplay(KeyNotation.Lancelot)} {(notationOk ? "PASS" : "FAIL")}");
        if (!notationOk) failed++;

        Console.WriteLine(failed == 0 ? "SELFTEST PASS" : $"SELFTEST FAIL ({failed})");
        return failed == 0 ? 0 : 1;
    }

    public static async Task<int> AnalyzeFile(string path)
    {
        try
        {
            var analyzer = new AudioAnalyzer();
            var result = await analyzer.AnalyzeAsync(path, new AnalysisOptions(true, true, 30, 250), CancellationToken.None);
            Console.WriteLine($"File: {path}");
            Console.WriteLine($"BPM: {result.Bpm:0.#} (confidence {result.BpmConfidence:0.00})");
            Console.WriteLine($"KEY: {result.Key?.ClassicName ?? "(none)"} (confidence {result.KeyConfidence:0.00})");
            return result.Bpm is null && result.Key is null ? 1 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("ANALYZE FAILED: " + ex.Message);
            return 1;
        }
    }

    private static float[] BuildClickTrack(double bpm, int seconds)
    {
        const int rate = 22050;
        var samples = new float[rate * seconds];
        var rng = new Random(7);
        var interval = 60.0 / bpm;
        for (var beat = 0; beat * interval < seconds; beat++)
        {
            var start = (int)(beat * interval * rate);
            for (var i = 0; i < rate * 0.06 && start + i < samples.Length; i++)
            {
                var t = i / (double)rate;
                var env = Math.Exp(-t * 45);
                var kick = Math.Sin(2 * Math.PI * (55 + 40 * Math.Exp(-t * 30)) * t) * env;
                var click = (rng.NextDouble() * 2 - 1) * env * 0.25;
                samples[start + i] += (float)(kick * 0.65 + click);
            }
        }
        return samples;
    }

    private static float[] BuildChordTrack(double f1, double f2, double f3, double bass, int seconds)
    {
        const int rate = 22050;
        var samples = new float[rate * seconds];
        var rng = new Random(11);
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / (double)rate;
            double v = 0;
            v += Tone(f1, t, 1.0);
            v += Tone(f2, t, 0.65);
            v += Tone(f3, t, 0.55);
            v += Tone(bass, t, 0.45);
            v += (rng.NextDouble() * 2 - 1) * 0.0015;
            var fade = Math.Min(1, Math.Min(t / 0.2, (seconds - t) / 0.2));
            samples[i] = (float)(v * 0.22 * Math.Max(0, fade));
        }
        return samples;
    }

    private static double Tone(double freq, double t, double gain)
    {
        return gain * (Math.Sin(2 * Math.PI * freq * t)
                       + 0.35 * Math.Sin(4 * Math.PI * freq * t)
                       + 0.18 * Math.Sin(6 * Math.PI * freq * t)
                       + 0.08 * Math.Sin(8 * Math.PI * freq * t));
    }
}
