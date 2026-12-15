using Lecksplorer.Analysis.Dsp;

namespace Lecksplorer.Analysis;

/// <summary>
/// Tempo estimation from a log-mel onset envelope. The track is split into
/// short windows so a long intro cannot hide the main tempo. The best window
/// tempo is then checked against its half and double values with a beat grid.
/// </summary>
public sealed class BpmDetector
{
    private const int FrameSize = 1024;
    private const int Hop = 256;
    private const int MelBands = 40;
    private const int WindowSeconds = 30;
    private const int MaxWindowCount = 5;
    private static readonly double[] OctaveFactors = { 0.5, 1.0, 2.0 };

    public TempoResult Detect(float[] samples, int sampleRate, double minBpm = 30, double maxBpm = 250)
    {
        if (samples.Length < sampleRate * 5) return TempoResult.Empty;
        minBpm = Math.Max(20, minBpm);
        maxBpm = Math.Min(300, maxBpm);
        if (maxBpm <= minBpm) return TempoResult.Empty;

        var windows = new List<TempoWindow>();
        foreach (var (start, length) in SelectWindows(samples.Length, sampleRate))
        {
            var (onset, accent) = BuildOnsetEnvelopes(samples, start, length, sampleRate);
            var fps = (double)sampleRate / Hop;
            if (onset.Length < 64 || onset.Length < fps * 6) continue;

            double energy = 0;
            foreach (var value in onset) energy += Math.Max(0, value);
            if (energy < 1e-3) continue;

            var (bpm, windowConfidence) = DetectFromOnset(onset, fps, minBpm, maxBpm);
            if (bpm <= 0) continue;
            windows.Add(new TempoWindow(bpm, windowConfidence, onset, accent, fps, energy) { Start = start, Length = length });
        }

        if (windows.Count == 0) return TempoResult.Empty;

        var maxEnergy = windows.Max(w => w.Energy);
        foreach (var window in windows)
            window.Weight = Math.Max(0.05, window.Energy / maxEnergy);

        var candidates = new List<double>();
        foreach (var window in windows)
        {
            foreach (var factor in OctaveFactors)
            {
                var bpm = window.Bpm * factor;
                if (bpm < minBpm || bpm > maxBpm) continue;
                if (candidates.Any(existing => Math.Abs(existing - bpm) < 0.4)) continue;
                candidates.Add(bpm);
            }
        }

        // A window supports a candidate directly, or with less weight when it
        // reports an octave of that candidate. Stronger windows count more.
        var bestBpm = 0.0;
        var bestSupport = -1.0;
        foreach (var candidate in candidates)
        {
            var support = 0.0;
            foreach (var window in windows)
            {
                var ratio = window.Bpm / candidate;
                if (Math.Abs(ratio - 1) < 0.035) support += window.Weight;
                else if (Math.Abs(ratio - 0.5) < 0.02 || Math.Abs(ratio - 2) < 0.04)
                    support += window.Weight * 0.45;
            }
            if (support > bestSupport + 1e-9)
            {
                bestSupport = support;
                bestBpm = candidate;
            }
        }

        if (bestBpm <= 0) return TempoResult.Empty;

        // The loudest section usually carries the main tempo. Use it when no
        // other section with a different tempo is nearly as strong. This keeps
        // a long, quiet intro from outvoting the body of the track.
        var strongestWindow = windows.OrderByDescending(w => w.Weight).First();
        var strongestOther = windows
            .Where(w => !IsOctaveRelated(w.Bpm, strongestWindow.Bpm))
            .OrderByDescending(w => w.Weight)
            .FirstOrDefault();
        if (strongestOther is null || strongestWindow.Weight >= strongestOther.Weight * 1.15)
            bestBpm = strongestWindow.Bpm;

        bestBpm = CorrectOctave(bestBpm, windows, minBpm, maxBpm);

        var strongest = RelevantWindows(windows, bestBpm)
            .OrderByDescending(w => w.Weight)
            .First();
        bestBpm = RefineWithBeatGrid(strongest.Onset, strongest.Fps, bestBpm, minBpm, maxBpm);

        var totalWeight = windows.Sum(w => w.Weight);
        var confidence = Math.Clamp(bestSupport / Math.Max(1e-9, totalWeight), 0, 1)
                         * (0.5 + 0.5 * Math.Clamp(strongest.Confidence, 0, 1));
        return new TempoResult(bestBpm, Math.Clamp(confidence, 0, 1), windows);
    }

    /// <summary>
    /// Merges a low-confidence result with the tempo from the AI back-end. A
    /// tempo that agrees is kept. A tempo that is not an octave apart replaces
    /// the current one. If the two differ by a factor of two, the low-frequency
    /// beat grid decides; when the grid is not clear, the current tempo stays.
    /// </summary>
    public double CombineWithAi(TempoResult current, double aiBpm)
    {
        if (aiBpm <= 0) return current.Bpm;
        if (current.Bpm <= 0) return aiBpm;
        if (Math.Abs(current.Bpm - aiBpm) <= current.Bpm * 0.03) return current.Bpm;
        if (!IsOctaveRelated(current.Bpm, aiBpm)) return aiBpm;
        return ChooseOctave(current, aiBpm);
    }

    private static double ChooseOctave(TempoResult current, double alternativeBpm)
    {
        var high = Math.Max(current.Bpm, alternativeBpm);
        var low = Math.Min(current.Bpm, alternativeBpm);
        if (Math.Abs(high / low - 2.0) > 0.08) return current.Bpm;

        var highGrid = AverageGrid(RelevantWindows(current.Windows, high), high);
        // Every second beat is clearly weaker: the grid is double the real pulse.
        if (highGrid.OnBeat > 1e-9 && highGrid.Alternation < 0.72) return low;

        var lowGrid = AverageGrid(RelevantWindows(current.Windows, low), low);
        // Strong energy between the low beats and no alternation on the high
        // grid: the low grid is only half the real pulse.
        if (lowGrid.OnBeat > 1e-9 && lowGrid.OffBeat / lowGrid.OnBeat > 0.62 &&
            highGrid.OnBeat > 1e-9 && highGrid.Alternation > 0.72)
            return high;

        return current.Bpm;
    }

    private static double CorrectOctave(double bpm, List<TempoWindow> windows, double minBpm, double maxBpm)
    {
        var (onBeat, offBeat, alternation) = AverageGrid(RelevantWindows(windows, bpm), bpm);
        if (onBeat <= 1e-9) return bpm;

        // If every second beat is clearly weaker, the grid is double the
        // real pulse. Move down one octave.
        if (alternation < 0.72 && bpm * 0.5 >= minBpm) return bpm * 0.5;

        // If there is strong energy between the beats and the double grid
        // does not alternate, the grid is only half the real pulse. Check up
        // to two doublings for windows that report a quarter of the tempo.
        for (var pass = 0; pass < 2; pass++)
        {
            if (offBeat / onBeat <= 0.62 || bpm * 2 > maxBpm) break;
            var doubleBpm = bpm * 2;
            var doubleGrid = AverageGrid(RelevantWindows(windows, doubleBpm), doubleBpm);
            if (doubleGrid.Alternation <= 0.72 || doubleGrid.OnBeat <= 0) break;
            bpm = doubleBpm;
            (onBeat, offBeat) = (doubleGrid.OnBeat, doubleGrid.OffBeat);
        }
        return bpm;
    }

    private static List<TempoWindow> RelevantWindows(List<TempoWindow> windows, double bpm)
    {
        var relevant = windows.Where(w => IsOctaveRelated(w.Bpm, bpm)).ToList();
        return relevant.Count > 0 ? relevant : windows;
    }

    internal static bool IsOctaveRelated(double a, double b)
    {
        if (a <= 0 || b <= 0) return false;
        var ratio = a / b;
        return Math.Abs(ratio - 1) < 0.035
               || Math.Abs(ratio - 0.5) < 0.02
               || Math.Abs(ratio - 2) < 0.04;
    }

    private static (double Bpm, double Confidence) DetectFromOnset(
        float[] onset, double fps, double minBpm, double maxBpm)
    {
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

            var score = TempoScore(ac, fps, bpm);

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
            var score = TempoScore(ac, fps, bpm);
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

    private static double TempoScore(double[] ac, double fps, double bpm)
    {
        var lag = 60.0 * fps / bpm;
        var harmonic = Interpolate(ac, lag) + 0.15 * Interpolate(ac, lag * 2);
        var prior = 0.72 + 0.28 * Math.Exp(-0.5 * Math.Pow(Math.Log2(bpm / 120.0) / 0.75, 2));
        return harmonic * prior;
    }

    private static double RefineWithBeatGrid(float[] onset, double fps, double estimate, double minBpm, double maxBpm)
    {
        var low = Math.Max(minBpm, estimate * 0.98);
        var high = Math.Min(maxBpm, estimate * 1.02);
        double bestBpm = estimate, bestScore = double.MinValue;

        for (var bpm = low; bpm <= high; bpm += 0.02)
        {
            var period = 60.0 * fps / bpm;
            if (period < 2) continue;
            for (var phase = 0.0; phase < period; phase += 0.5)
            {
                var score = GridMean(onset, period, phase);
                if (score < 0) continue;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestBpm = bpm;
                }
            }
        }
        return bestBpm;
    }

    private static (double OnBeat, double OffBeat, double Alternation) AverageGrid(
        List<TempoWindow> windows, double bpm)
    {
        double on = 0, off = 0, alternation = 0, weight = 0;
        foreach (var window in windows)
        {
            var measured = MeasureGrid(window.Accent.Length > 0 ? window.Accent : window.Onset,
                window.Fps, bpm);
            if (measured.OnBeat <= 0) continue;
            var w = window.Weight;
            on += measured.OnBeat * w;
            off += measured.OffBeat * w;
            alternation += measured.Alternation * w;
            weight += w;
        }
        if (weight <= 0) return (0, 0, 0);
        return (on / weight, off / weight, alternation / weight);
    }

    private static (double OnBeat, double OffBeat, double Alternation) MeasureGrid(
        float[] onset, double fps, double bpm)
    {
        var period = 60.0 * fps / bpm;
        if (period < 2) return (0, 0, 0);

        double bestMean = -1, bestPhase = 0;
        for (var phase = 0.0; phase < period; phase += 0.5)
        {
            var mean = GridMean(onset, period, phase);
            if (mean < 0) continue;
            if (mean > bestMean)
            {
                bestMean = mean;
                bestPhase = phase;
            }
        }

        if (bestMean < 0) return (0, 0, 0);

        double on = 0, off = 0, even = 0, odd = 0;
        int onCount = 0, evenCount = 0, oddCount = 0;
        for (var pos = bestPhase; pos < onset.Length - 1; pos += period)
        {
            var value = OnsetAt(onset, pos);
            on += value;
            if ((onCount & 1) == 0) { even += value; evenCount++; }
            else { odd += value; oddCount++; }
            off += OnsetAt(onset, pos + period * 0.5);
            onCount++;
        }

        if (onCount < 4) return (0, 0, 0);
        var onMean = on / onCount;
        var offMean = off / onCount;
        var evenMean = evenCount > 0 ? even / evenCount : 0;
        var oddMean = oddCount > 0 ? odd / oddCount : 0;
        var high = Math.Max(evenMean, oddMean);
        var low = Math.Min(evenMean, oddMean);
        var alternation = high > 1e-9 ? low / high : 0;
        return (onMean, offMean, alternation);
    }

    private static double GridMean(float[] onset, double period, double phase)
    {
        double sum = 0;
        var count = 0;
        for (var pos = phase; pos < onset.Length - 1; pos += period)
        {
            sum += OnsetAt(onset, pos);
            count++;
        }
        return count < 4 ? -1 : sum / count;
    }

    private static double OnsetAt(float[] onset, double position)
    {
        if (position < 0 || position >= onset.Length - 1) return 0;
        return Math.Max(0, Interpolate(onset, position));
    }

    private static List<(int Start, int Length)> SelectWindows(int totalSamples, int sampleRate)
    {
        var window = Math.Min(totalSamples, sampleRate * WindowSeconds);
        var result = new List<(int Start, int Length)>();
        if (window <= 0) return result;

        if (totalSamples <= window * 3 / 2)
        {
            result.Add((0, totalSamples));
            return result;
        }

        if (totalSamples < sampleRate * 120)
        {
            result.Add((0, window));
            result.Add((totalSamples - window, window));
            return result;
        }

        var count = MaxWindowCount;
        var span = totalSamples - window;
        for (var i = 0; i < count; i++)
        {
            // Skip the first and last tenth. Intros and outros are often quiet.
            var fraction = 0.10 + 0.80 * i / (count - 1);
            var start = (int)(span * fraction);
            if (result.Count > 0 && start - result[^1].Start < sampleRate * 5) continue;
            result.Add((start, window));
        }
        return result;
    }

    private static (float[] Full, float[] Accent) BuildOnsetEnvelopes(
        float[] samples, int start, int length, int sampleRate)
    {
        var window = Fft.HannWindow(FrameSize);
        var filters = BuildMelFilters(sampleRate);
        var frames = Math.Max(0, (length - FrameSize) / Hop);
        if (frames < 2) return (Array.Empty<float>(), Array.Empty<float>());

        var bands = new float[frames, MelBands];
        var re = new float[FrameSize];
        var im = new float[FrameSize];

        for (var f = 0; f < frames; f++)
        {
            Array.Clear(re);
            Array.Clear(im);
            var offset = start + f * Hop;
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
        var accentFlux = new float[frames];
        for (var f = 1; f < frames; f++)
        {
            double sum = 0;
            double accent = 0;
            for (var b = 0; b < MelBands; b++)
            {
                var diff = bands[f, b] - bands[f - 1, b];
                if (diff <= 0) continue;
                sum += diff;
                if (b < 12) accent += diff;
            }
            flux[f] = (float)sum;
            accentFlux[f] = (float)accent;
        }

        return (NormalizeEnvelope(flux, sampleRate), NormalizeEnvelope(accentFlux, sampleRate));
    }

    private static float[] NormalizeEnvelope(float[] flux, int sampleRate)
    {
        // Remove the slow trend so that a constant pad does not create beats.
        var smooth = new float[flux.Length];
        var radius = Math.Max(2, (int)(sampleRate / (double)Hop * 0.4));
        double running = 0;
        for (var i = 0; i < flux.Length; i++)
        {
            running += flux[i];
            if (i >= radius * 2 + 1) running -= flux[i - radius * 2 - 1];
            var count = Math.Min(i + 1, radius * 2 + 1);
            smooth[i] = flux[i] - (float)(running / count);
            if (smooth[i] < 0) smooth[i] = 0;
        }

        // Normalize to unit standard deviation.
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

    public sealed class TempoResult
    {
        internal static readonly TempoResult Empty = new(0, 0, new List<TempoWindow>());

        internal TempoResult(double bpm, double confidence, List<TempoWindow> windows)
        {
            Bpm = bpm;
            Confidence = confidence;
            Windows = windows;
        }

        public double Bpm { get; }
        public double Confidence { get; }
        internal List<TempoWindow> Windows { get; }

        public (int Start, int Length)? StrongestWindow
        {
            get
            {
                if (Windows.Count == 0) return null;
                var strongest = Windows.OrderByDescending(w => w.Weight).First();
                return (strongest.Start, strongest.Length);
            }
        }
    }

    internal sealed class TempoWindow
    {
        public TempoWindow(double bpm, double confidence, float[] onset, float[] accent, double fps, double energy)
        {
            Bpm = bpm;
            Confidence = confidence;
            Onset = onset;
            Accent = accent;
            Fps = fps;
            Energy = energy;
        }

        public double Bpm { get; }
        public double Confidence { get; }
        public float[] Onset { get; }
        public float[] Accent { get; }
        public double Fps { get; }
        public double Energy { get; }
        public double Weight { get; set; } = 1;
        public int Start { get; init; }
        public int Length { get; init; }
    }
}
