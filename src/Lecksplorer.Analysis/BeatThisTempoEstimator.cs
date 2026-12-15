using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Lecksplorer.Analysis;

/// <summary>
/// Tempo estimation with the Beat This! neural network (JKU Linz, ISMIR 2024)
/// running locally through ONNX Runtime. The network marks beats in a log-mel
/// spectrogram; the tempo comes from the spacing of those beats.
/// </summary>
public sealed class BeatThisTempoEstimator
{
    public const int SampleRate = FfmpegDecoder.AnalysisSampleRate;
    public const double Fps = 50;

    // The network was trained on 1500-frame chunks (30 s at 50 fps). Keep the
    // audio a little shorter so one pass always covers the whole window.
    public const double MaxAnalysisSeconds = 29.0;

    private static readonly Lazy<InferenceSession> LogMel = new(() => CreateSession(BeatThisModel.LogMelPath));
    private static readonly Lazy<InferenceSession> Network = new(() => CreateSession(BeatThisModel.NetworkPath));

    private static InferenceSession CreateSession(string path)
    {
        var options = new SessionOptions();
        options.IntraOpNumThreads = Math.Max(1, Math.Min(4, Environment.ProcessorCount));
        return new InferenceSession(path, options);
    }

    public async Task<double> EstimateBpmAsync(
        float[] samples, int start, int length, int sampleRate,
        double minBpm, double maxBpm, CancellationToken ct)
    {
        if (sampleRate != SampleRate) return 0;
        start = Math.Clamp(start, 0, samples.Length);
        length = Math.Clamp(length, 0, samples.Length - start);
        var cap = (int)(SampleRate * MaxAnalysisSeconds);
        if (length > cap) length = cap;
        if (length < SampleRate * 5) return 0;

        await BeatThisModel.EnsureAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return await Task.Run(() => Estimate(samples, start, length, minBpm, maxBpm), ct).ConfigureAwait(false);
    }

    private static double Estimate(float[] samples, int start, int length, double minBpm, double maxBpm)
    {
        var audio = new DenseTensor<float>(new[] { 1, length });
        samples.AsSpan(start, length).CopyTo(audio.Buffer.Span);

        float[] mel;
        int frames;
        using (var melResult = LogMel.Value.Run(new[] { NamedOnnxValue.CreateFromTensor("audio", audio) }))
        {
            var tensor = melResult.First(r => r.Name == "mel").AsTensor<float>();
            frames = tensor.Dimensions[0];
            if (frames < 16 || tensor.Dimensions[1] != 128) return 0;
            mel = tensor.ToArray();
        }

        var input = new DenseTensor<float>(new[] { 1, frames, 128 });
        mel.AsSpan(0, frames * 128).CopyTo(input.Buffer.Span);

        float[] logits;
        using (var prediction = Network.Value.Run(new[] { NamedOnnxValue.CreateFromTensor("mel", input) }))
        {
            var tensor = prediction.First(r => r.Name == "beat_logits").AsTensor<float>();
            logits = tensor.ToArray();
        }
        return TempoFromLogits(logits, Fps, minBpm, maxBpm);
    }

    /// <summary>
    /// Turns framewise beat logits (50 values per second) into a tempo. Peaks
    /// above probability 0.5 are beats; the tempo is the average spacing of
    /// the beats close to the median spacing, which ignores a few missed beats.
    /// Returns 0 when fewer than four beats were found.
    /// </summary>
    public static double TempoFromLogits(float[] logits, double fps, double minBpm, double maxBpm)
    {
        var peaks = PickPeaks(logits);
        if (peaks.Count < 4 || fps <= 0) return 0;

        var times = new double[peaks.Count];
        for (var i = 0; i < peaks.Count; i++)
        {
            var frame = peaks[i];
            var position = (double)frame;
            if (frame > 0 && frame < logits.Length - 1)
            {
                var left = logits[frame - 1];
                var center = logits[frame];
                var right = logits[frame + 1];
                var curvature = left - 2 * center + right;
                if (curvature < -1e-9)
                    position += 0.5 * (left - right) / curvature;
            }
            times[i] = position / fps;
        }

        var intervals = new List<double>(times.Length - 1);
        for (var i = 1; i < times.Length; i++)
        {
            var interval = times[i] - times[i - 1];
            if (interval > 0) intervals.Add(interval);
        }
        if (intervals.Count == 0) return 0;
        intervals.Sort();
        var median = intervals[intervals.Count / 2];

        double sum = 0;
        var count = 0;
        foreach (var interval in intervals)
        {
            if (Math.Abs(interval - median) > median * 0.15) continue;
            sum += interval;
            count++;
        }
        if (count == 0 || sum <= 0) return 0;

        var bpm = 60.0 * count / sum;
        while (bpm > maxBpm && bpm * 0.5 >= minBpm) bpm *= 0.5;
        while (bpm < minBpm && bpm * 2 <= maxBpm) bpm *= 2;
        return bpm >= minBpm && bpm <= maxBpm ? bpm : 0;
    }

    private static List<int> PickPeaks(float[] logits)
    {
        const int radius = 3; // same +/-70 ms window as the original minimal postprocessor
        var candidates = new List<int>();
        for (var i = 0; i < logits.Length; i++)
        {
            if (logits[i] <= 0) continue; // probability above 0.5
            var isMax = true;
            var firstOfPlateau = true;
            var from = Math.Max(0, i - radius);
            var to = Math.Min(logits.Length - 1, i + radius);
            for (var k = from; k <= to; k++)
            {
                if (logits[k] > logits[i]) { isMax = false; break; }
                if (k < i && logits[k] == logits[i]) firstOfPlateau = false;
            }
            if (isMax && firstOfPlateau) candidates.Add(i);
        }

        // Merge peaks within one frame of each other to their average position.
        var peaks = new List<int>();
        if (candidates.Count == 0) return peaks;
        double position = candidates[0];
        var count = 1;
        for (var i = 1; i < candidates.Count; i++)
        {
            var next = candidates[i];
            if (next - position <= 1)
            {
                count++;
                position += (next - position) / count;
            }
            else
            {
                peaks.Add((int)Math.Round(position));
                position = next;
                count = 1;
            }
        }
        peaks.Add((int)Math.Round(position));
        return peaks;
    }
}
