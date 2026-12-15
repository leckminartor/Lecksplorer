using Lecksplorer.Core.Models;

namespace Lecksplorer.Core.Settings;

public sealed class AppSettings
{
    public string RecentFolder { get; set; } = string.Empty;
    public double WindowWidth { get; set; } = 1180;
    public double WindowHeight { get; set; } = 780;
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public bool WindowMaximized { get; set; }
    public double[] ColumnWidths { get; set; } = { 250, 250, 105, 80, 80, 150 };
    public bool Recurse { get; set; } = true;
    public bool RetainFileDate { get; set; }
    public int ThreadPriority { get; set; } = 3; // 0 Idle .. 6 TimeCritical; 3 = Normal
    public int Threads { get; set; } = Math.Max(1, Environment.ProcessorCount);
    public bool GetBpm { get; set; } = true;
    public bool GetKey { get; set; } = true;
    public bool SaveTags { get; set; }
    public bool UpdateReadOnly { get; set; } = true;
    public KeyNotation Notation { get; set; } = KeyNotation.Classic;
    public int MinBpm { get; set; } = 30;
    public int MaxBpm { get; set; } = 250;
    public bool UseAiTempo { get; set; }
    public bool UpdateCommonTags { get; set; }
    public CommentMode CommentMode { get; set; } = CommentMode.None;
    public bool UpdateInitialKeyTag { get; set; } = true;
    public bool UpdateTbpmTag { get; set; } = true;
    public Id3VersionChoice Id3Version { get; set; } = Id3VersionChoice.Auto;
    public bool CheckUpdatesAtStartup { get; set; } = true;
    public bool AutoScroll { get; set; } = true;
    public bool ShowCompletionDialog { get; set; } = true;
    public bool ShowToolbarCaptions { get; set; } = true;
    public bool ShellIntegration { get; set; } = true;
    public string Language { get; set; } = "en";
    public string UpdateUrl { get; set; } = string.Empty;

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.ColumnWidths = (double[])ColumnWidths.Clone();
        return copy;
    }

    public void Normalize()
    {
        if (WindowWidth < 800) WindowWidth = 1180;
        if (WindowHeight < 560) WindowHeight = 780;
        if (ColumnWidths is null || ColumnWidths.Length != 6)
            ColumnWidths = new double[] { 250, 250, 105, 80, 80, 150 };
        if (Threads < 1) Threads = 1;
        if (Threads > Math.Max(1, Environment.ProcessorCount * 2)) Threads = Environment.ProcessorCount;
        if (MinBpm < 20) MinBpm = 20;
        if (MaxBpm > 400) MaxBpm = 400;
        if (MaxBpm <= MinBpm + 10) MaxBpm = MinBpm + 10;
        ThreadPriority = Math.Clamp(ThreadPriority, 0, 6);
        if (Language is not ("en" or "de" or "ru")) Language = "en";
    }
}

public enum CommentMode
{
    None = 0,
    InFront = 1,
    Overwrite = 2
}

public enum Id3VersionChoice
{
    Auto = 0,
    V24 = 1,
    V23 = 2
}
