namespace Lecksplorer.Core.Models;

/// <summary>One audio file in the list. Plain data; the UI wraps it in a view model.</summary>
public sealed class Track
{
    public required string Path { get; init; }
    public string FileName => System.IO.Path.GetFileName(Path);
    public string Artist { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public uint Year { get; set; }
    public string Comment { get; set; } = string.Empty;
    public TimeSpan Duration { get; set; }
    public double? Bpm { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Status { get; set; } = "Not analyzed";
    public bool IsChecked { get; set; }
    public string? Error { get; set; }
    public long Size { get; set; }
    public DateTime Modified { get; set; }
    public string Format { get; set; } = string.Empty;
    public byte[]? Cover { get; set; }

    public string ArtistOrFileName => string.IsNullOrWhiteSpace(Artist) ? FileName : Artist;
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? System.IO.Path.GetFileNameWithoutExtension(Path) : Title;
    public string DurationText => Duration.TotalHours >= 1
        ? $"{(int)Duration.TotalHours}:{Duration.Minutes:00}:{Duration.Seconds:00}"
        : $"{Duration.Minutes}:{Duration.Seconds:00}";
}
