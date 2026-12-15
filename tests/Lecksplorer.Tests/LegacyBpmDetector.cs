using Lecksplorer.Analysis.Dsp;

namespace Lecksplorer.Tests;

/// <summary>
/// Snapshot of the detector before the multi-window and octave changes.
/// The benchmark test uses it as the "before" measurement.
/// </summary>
internal sealed class LegacyBpmDetector
{
    private const int FrameSize = 1024;
    private const int Hop = 256;
    private const int MelBands = 40;

    public (double Bpm, double Confidence) Detect(float[] samples, int sampleRate, double minBpm = 30, double maxBpm = 250)
    {
        if (samples.Length < sampleRate * 5) return (0, 0);

        var onset = BuildOnsetEnvelope(samples, sampleRate);
        if (onset.Length < 64) return (0, 0);

        var fps = (double)sampleRate / Hop;
        var ac = Autocorrelation(onset);
        var maxLag = Math.Min(ac.Length - 1, (int)Math.Ceiling(60.0 * fps / Math.Max(20, minBpm)));
        var minLag = Math.Max(1, (int)Math.Floor(60.0 * fps / Math.Max(21, maxBpm)));

        double bestScore = -1, bestBpm = 0;
        double secondScore = -1;
        const double step = 0.05;
        for (var bpm = minBpm; bpm <= maxBpm; bpm += step)
        {
            var lag = 60.0 * fps / bpm;
            if (lag > maxLag || lag < minLag) continue;

            var s1 = Interpolate(ac, lag);
            var s2 = Interpolate(ac, lag * 2);
            var harmonic = s1 + 0.15 * s2;
            var prior = 0.72 + 0.28 * Math.Exp(-0.5 * Math.Pow(Math.Log2(bpm / 120.0) / 0.75, 2));
            var score = harmonic * prior;

            if (score > bestScore)
            {
                secondScore = bestScore;
                bestScore = score;
                bestBpm = bpm;
            }
            else if (score > secondScore)
            {
                secondScore = score;
            }
        }

        if (bestBpm <= 0) return (0, 0);

        var refined = bestBpm;
        var bestRefined = bestScore;
        for (var bpm = Math.Max(minBpm, bestBpm - 1); bpm <= Math.Min(maxBpm, bestBpm + 1); bpm += 0.01)
        {
            var lag = 60.0 * fps / bpm;
            var score = (Interpolate(ac, lag) + 0.15 * Interpolate(ac, lag * 2))
                        * (0.72 + 0.28 * Math.Exp(-0.5 * Math.Pow(Math.Log2(bpm / 120.0) / 0.75, 2)));
            if (score > bestRefined)
            {
                bestRefined = score;
                refined = bpm;
            }
        }

        refined = RefineWithBeatGrid(onset, fps, refined, minBpm, maxBpm);

        var confidence = Math.Clamp((bestScore - Math.Max(0, secondScore)) / Math.Max(0.0001, bestScore) * 2.0, 0, 1);
        if (confidence < 0.08) confidence = Math.Clamp(bestScore, 0, 1) * 0.5;
        return (refined, confidence);
    }

    private static double RefineWithBeatGrid(float[] onset, double fps, double estimate, double minBpm, double maxBpm)
    {
        var low = Math.Max(minBpm, estimate * 0.94);
        var high = Math.Min(maxBpm, estimate * 1.06);
        double bestBpm = estimate, bestScore = double.MinValue;

        for (var bpm = low; bpm <= high; bpm += 0.02)
        {
            var period = 60.0 * fps / bpm;
            if (period < 2) continue;
            for (var phase = 0.0; phase < period; phase += 0.5)
            {
                double sum = 0;
                var count = 0;
                for (var pos = phase; pos < onset.Length - 1; pos += period)
                {
                    sum += Interpolate(onset, pos);
                    count++;
                }
                if (count < 4) continue;
                var score = sum / count;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestBpm = bpm;
                }
            }
        }
        return bestBpm;
    }

    private static float[] BuildOnsetEnvelope(float[] samples, int sampleRate)
    {
        var window = Fft.HannWindow(FrameSize);
        var filters = BuildMelFilters(sampleRate);
        var frames = Math.Max(0, (samples.Length - FrameSize) / Hop);
        if (frames < 2) return Array.Empty<float>();

        var bands = new float[frames, MelBands];
        var re = new float[FrameSize];
        var im = new float[FrameSize];

        for (var f = 0; f < frames; f++)
        {
            Array.Clear(re);
            Array.Clear(im);
            var offset = f * Hop;
            for (var i = 0; i < FrameSize; i++) re[i] = samples[offset + i] * window[i];
            Fft.Transform(re, im);

            for (var b = 0; b < MelBands; b++)
            {
                double sum = 0;
                var (lo, hi, weights) = filters[b];
                for (var k = lo; k < hi; k++)
                {
                    var power = re[k] * re[k] + im[k] * im[k];
                    sum += power * weights[k - lo];
                }
                bands[f, b] = (float)Math.Log(1.0 + sum * 50.0);
            }
        }

        var flux = new float[frames];
        for (var f = 1; f < frames; f++)
        {
            double sum = 0;
            for (var b = 0; b < MelBands; b++)
            {
                var diff = bands[f, b] - bands[f - 1, b];
                if (diff > 0) sum += diff;
            }
            flux[f] = (float)sum;
        }

        var smooth = new float[frames];
        var radius = Math.Max(2, (int)(sampleRate / (double)Hop * 0.4));
        double running = 0;
        for (var i = 0; i < frames; i++)
        {
            running += flux[i];
            if (i >= radius * 2 + 1) running -= flux[i - radius * 2 - 1];
            var count = Math.Min(i + 1, radius * 2 + 1);
            smooth[i] = flux[i] - (float)(running / count);
            if (smooth[i] < 0) smooth[i] = 0;
        }

        double mean = smooth.Average();
        double variance = 0;
        for (var i = 0; i < smooth.Length; i++) variance += (smooth[i] - mean) * (smooth[i] - mean);
        var std = Math.Sqrt(variance / Math.Max(1, smooth.Length));
        if (std < 1e-9) return Array.Empty<float>();
        for (var i = 0; i < smooth.Length; i++) smooth[i] = (float)((smooth[i] - mean) / std);
        return smooth;
    }

    private static (int Lo, int Hi, float[] Weights)[] BuildMelFilters(int sampleRate)
    {
        var fftBins = FrameSize / 2 + 1;
        var melMin = Mel(30);
        var melMax = Mel(Math.Min(11000, sampleRate / 2.0 - 100));
        var points = new double[MelBands + 2];
        for (var i = 0; i < points.Length; i++)
            points[i] = InvMel(melMin + (melMax - melMin) * i / (points.Length - 1));

        var filters = new (int, int, float[])[MelBands];
        for (var b = 0; b < MelBands; b++)
        {
            var left = points[b];
            var center = points[b + 1];
            var right = points[b + 2];
            var lo = Math.Max(0, (int)Math.Floor(left / (sampleRate / 2.0) * (fftBins - 1)));
            var hi = Math.Min(fftBins, (int)Math.Ceiling(right / (sampleRate / 2.0) * (fftBins - 1)) + 1);
            var weights = new float[Math.Max(1, hi - lo)];
            for (var k = lo; k < hi; k++)
            {
                var freq = k * (sampleRate / 2.0) / (fftBins - 1);
                var w = freq <= center
                    ? (freq - left) / Math.Max(1e-9, center - left)
                    : (right - freq) / Math.Max(1e-9, right - center);
                weights[k - lo] = (float)Math.Max(0, w);
            }
            filters[b] = (lo, hi, weights);
        }
        return filters;
    }

    private static double Mel(double hz) => 2595 * Math.Log10(1 + hz / 700.0);
    private static double InvMel(double mel) => 700 * (Math.Pow(10, mel / 2595.0) - 1);

    private static double[] Autocorrelation(float[] x)
    {
        var n = x.Length;
        var ac = new double[Math.Min(n, 4096)];
        for (var lag = 0; lag < ac.Length; lag++)
        {
            double sum = 0;
            for (var i = 0; i + lag < n; i++) sum += x[i] * x[i + lag];
            ac[lag] = sum / Math.Max(1, n - lag);
        }
        var zero = ac.Length > 0 ? Math.Max(1e-12, ac[0]) : 1;
        for (var i = 0; i < ac.Length; i++) ac[i] /= zero;
        return ac;
    }

    private static double Interpolate(double[] a, double index)
    {
        if (index < 0 || index >= a.Length - 1) return 0;
        var i = (int)index;
        var frac = index - i;
        return a[i] * (1 - frac) + a[i + 1] * frac;
    }

    private static double Interpolate(float[] a, double index)
    {
        if (index < 0 || index >= a.Length - 1) return 0;
        var i = (int)index;
        var frac = index - i;
        return a[i] * (1 - frac) + a[i + 1] * frac;
    }
}
