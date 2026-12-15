namespace Lecksplorer.Core.Models;

public sealed class AnalysisResult
{
    public double? Bpm { get; init; }
    public double BpmConfidence { get; init; }
    public MusicalKey? Key { get; init; }
    public double KeyConfidence { get; init; }
    public TimeSpan AnalyzedLength { get; init; }
    public string? Warning { get; init; }
}
