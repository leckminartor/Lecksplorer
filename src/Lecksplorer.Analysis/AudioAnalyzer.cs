using Lecksplorer.Core.Models;

namespace Lecksplorer.Analysis;

public sealed record AnalysisOptions(
    bool GetBpm,
    bool GetKey,
    double MinBpm,
    double MaxBpm,
    bool UseAiTempo = false);

public sealed class AudioAnalyzer
{
    // Below this BPM confidence the optional Beat This! back-end checks the tempo.
    public const double AiFallbackConfidence = 0.6;
    private const int WindowSeconds = 30;

    private readonly FfmpegDecoder _decoder = new();
    private readonly BpmDetector _bpm = new();
    private readonly KeyDetector _key = new();
    private readonly BeatThisTempoEstimator _ai = new();

    public async Task<AnalysisResult> AnalyzeAsync(string path, AnalysisOptions options, CancellationToken ct)
    {
        var audio = await _decoder.DecodeAsync(path, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        double? bpm = null;
        var bpmConfidence = 0.0;
        MusicalKey? key = null;
        var keyConfidence = 0.0;
        string? warning = null;

        if (options.GetBpm)
        {
            // The regular detector always runs first. Only a low-confidence
            // result asks the local AI back-end for a second opinion.
            var result = _bpm.Detect(audio.Samples, audio.SampleRate, options.MinBpm, options.MaxBpm);
            if (result.Bpm > 0)
            {
                bpm = Math.Round(result.Bpm, 1);
                bpmConfidence = result.Confidence;
            }

            if (options.UseAiTempo && result.Confidence < AiFallbackConfidence)
            {
                try
                {
                    var (start, length) = result.StrongestWindow
                        ?? (0, Math.Min(audio.Samples.Length, audio.SampleRate * WindowSeconds));
                    var aiBpm = await _ai.EstimateBpmAsync(audio.Samples, start, length,
                        audio.SampleRate, options.MinBpm, options.MaxBpm, ct).ConfigureAwait(false);
                    if (aiBpm > 0)
                        bpm = Math.Round(_bpm.CombineWithAi(result, aiBpm), 1);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    warning = "AI tempo check failed: " + ex.Message;
                }
            }
        }

        if (options.GetKey)
        {
            var result = _key.Detect(audio.Samples, audio.SampleRate);
            key = result.Key;
            keyConfidence = result.Confidence;
        }

        return new AnalysisResult
        {
            Bpm = bpm,
            BpmConfidence = bpmConfidence,
            Key = key,
            KeyConfidence = keyConfidence,
            AnalyzedLength = audio.Duration,
            Warning = warning
        };
    }
}
