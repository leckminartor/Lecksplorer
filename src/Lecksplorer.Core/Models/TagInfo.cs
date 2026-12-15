namespace Lecksplorer.Core.Models;

/// <summary>Metadata read from an audio file.</summary>
public sealed class TagInfo
{
    public string Artist { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public uint Year { get; set; }
    public string Comment { get; set; } = string.Empty;
    public TimeSpan Duration { get; set; }
    public double? Bpm { get; set; }
    public string Key { get; set; } = string.Empty;
    public int Bitrate { get; set; }
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public string Codec { get; set; } = string.Empty;
    public string TagTypes { get; set; } = string.Empty;
    public byte[]? Cover { get; set; }
}
