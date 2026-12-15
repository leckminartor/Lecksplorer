using Lecksplorer.Analysis.Dsp;
using Lecksplorer.Core.Models;

namespace Lecksplorer.Analysis;

/// <summary>
/// Chroma-based key estimation with tuning correction and Krumhansl-Kessler
/// major/minor profiles. Returns the classic key name and a confidence value.
/// </summary>
public sealed class KeyDetector
{
    private const int FrameSize = 4096;
    private const int Hop = 2048;

    private static readonly double[] MajorProfile =
        { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 };
    private static readonly double[] MinorProfile =
        { 6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17 };

    public (MusicalKey Key, double Confidence) Detect(float[] samples, int sampleRate)
    {
        if (samples.Length < sampleRate * 3) return (new MusicalKey(0, KeyMode.Major), 0);

        var frames = (samples.Length - FrameSize) / Hop;
        if (frames < 4) return (new MusicalKey(0, KeyMode.Major), 0);

        var window = Fft.HannWindow(FrameSize);
        var re = new float[FrameSize];
        var im = new float[FrameSize];
        var maxBin = Math.Min(FrameSize / 2, (int)(2200.0 / (sampleRate / 2.0) * (FrameSize / 2)));
        var minBin = Math.Max(1, (int)(50.0 / (sampleRate / 2.0) * (FrameSize / 2)));

        // First pass: tuning offset from fractional MIDI values.
        double sin = 0, cos = 0, weightSum = 0;
        for (var f = 0; f < frames; f += 2)
        {
            FillSpectrum(samples, f * Hop, window, re, im);
            for (var k = minBin; k <= maxBin; k++)
            {
                var power = re[k] * re[k] + im[k] * im[k];
                if (power < 1e-7) continue;
                var freq = k * (sampleRate / 2.0) / (FrameSize / 2);
                var midi = 69 + 12 * Math.Log2(freq / 440.0);
                var phase = 2 * Math.PI * midi;
                var w = Math.Sqrt(power);
                sin += Math.Sin(phase) * w;
                cos += Math.Cos(phase) * w;
                weightSum += w;
            }
        }

        var tuning = weightSum > 0 ? Math.Atan2(sin, cos) / (2 * Math.PI) : 0;
        if (tuning > 0.5) tuning -= 1;
        if (tuning < -0.5) tuning += 1;

        var chroma = new double[12];
        double totalEnergy = 0;
        for (var f = 0; f < frames; f++)
        {
            FillSpectrum(samples, f * Hop, window, re, im);
            double frameEnergy = 0;
            for (var k = minBin; k <= maxBin; k++)
                frameEnergy += re[k] * re[k] + im[k] * im[k];
            if (frameEnergy < 1e-5) continue;
            totalEnergy += frameEnergy;

            for (var k = minBin; k <= maxBin; k++)
            {
                var power = re[k] * re[k] + im[k] * im[k];
                if (power < 1e-8) continue;
                var freq = k * (sampleRate / 2.0) / (FrameSize / 2);
                var midi = 69 + 12 * Math.Log2(freq / 440.0) - tuning;
                var pc = ((int)Math.Round(midi) % 12 + 12) % 12;
                chroma[pc] += Math.Log(1.0 + power * 200.0);
            }
        }

        if (totalEnergy <= 0 || chroma.Sum() <= 0) return (new MusicalKey(0, KeyMode.Major), 0);

        // Normalize chroma to zero mean and unit norm.
        var mean = chroma.Average();
        for (var i = 0; i < 12; i++) chroma[i] -= mean;
        var norm = Math.Sqrt(chroma.Sum(v => v * v));
        if (norm < 1e-9) return (new MusicalKey(0, KeyMode.Major), 0);
        for (var i = 0; i < 12; i++) chroma[i] /= norm;

        var scores = new List<(MusicalKey Key, double Score)>(24);
        for (var tonic = 0; tonic < 12; tonic++)
        {
            scores.Add((new MusicalKey(tonic, KeyMode.Major), Correlate(chroma, MajorProfile, tonic)));
            scores.Add((new MusicalKey(tonic, KeyMode.Minor), Correlate(chroma, MinorProfile, tonic)));
        }

        scores.Sort((a, b) => b.Score.CompareTo(a.Score));
        var best = scores[0];
        var second = scores[1];
        var confidence = Math.Clamp((best.Score - second.Score) / Math.Max(0.001, Math.Abs(best.Score)) * 1.7, 0, 1);
        return (best.Key, confidence);
    }

    private static void FillSpectrum(float[] samples, int offset, float[] window, float[] re, float[] im)
    {
        Array.Clear(re);
        Array.Clear(im);
        for (var i = 0; i < FrameSize; i++) re[i] = samples[offset + i] * window[i];
        Fft.Transform(re, im);
    }

    private static double Correlate(double[] chroma, double[] profile, int tonic)
    {
        double sum = 0;
        for (var i = 0; i < 12; i++)
            sum += chroma[i] * profile[(i - tonic + 12) % 12];
        return sum;
    }
}
