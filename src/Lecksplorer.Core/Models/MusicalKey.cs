namespace Lecksplorer.Core.Models;

public enum KeyNotation
{
    Classic = 0,
    OpenKey = 1,
    Lancelot = 2
}

public enum KeyMode
{
    Major,
    Minor
}

/// <summary>A musical key with conversion to the three supported notations.</summary>
public sealed record MusicalKey(int Tonic, KeyMode Mode)
{
    private static readonly string[] SharpNames =
        { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    // Camelot wheel, index by tonic. Major: C=8B, minor: A=8A.
    private static readonly int[] MajorCamelot = { 8, 3, 10, 5, 12, 7, 2, 9, 4, 11, 6, 1 };
    private static readonly int[] MinorCamelot = { 5, 12, 7, 2, 9, 4, 11, 6, 1, 8, 3, 10 };

    // Open Key: C=1d, A=1m.
    private static readonly int[] MajorOpenKey = { 1, 8, 3, 10, 5, 12, 7, 2, 9, 4, 11, 6 };
    private static readonly int[] MinorOpenKey = { 10, 5, 12, 7, 2, 9, 4, 11, 6, 1, 8, 3 };

    public string ClassicName
    {
        get
        {
            var n = SharpNames[((Tonic % 12) + 12) % 12];
            return Mode == KeyMode.Major ? n : n + "m";
        }
    }

    public string ToDisplay(KeyNotation notation) => notation switch
    {
        KeyNotation.OpenKey => Mode == KeyMode.Major
            ? $"{MajorOpenKey[Tonic]}d"
            : $"{MinorOpenKey[Tonic]}m",
        KeyNotation.Lancelot => Mode == KeyMode.Major
            ? $"{MajorCamelot[Tonic]}B"
            : $"{MinorCamelot[Tonic]}A",
        _ => ClassicName
    };

    public override string ToString() => ClassicName;

    public static bool TryParseClassic(string? text, out MusicalKey key)
    {
        key = new MusicalKey(0, KeyMode.Major);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim();
        var minor = s.EndsWith("m", StringComparison.OrdinalIgnoreCase) &&
                    !s.EndsWith("maj", StringComparison.OrdinalIgnoreCase);
        if (minor) s = s[..^1];
        s = s.Replace("♯", "#").Replace("♭", "b").Trim();
        var idx = Array.FindIndex(SharpNames, n => string.Equals(n, s, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            // Accept common flat spellings.
            idx = s.ToUpperInvariant() switch
            {
                "DB" => 1, "EB" => 3, "GB" => 6, "AB" => 8, "BB" => 10,
                _ => -1
            };
        }
        if (idx < 0) return false;
        key = new MusicalKey(idx, minor ? KeyMode.Minor : KeyMode.Major);
        return true;
    }
}
