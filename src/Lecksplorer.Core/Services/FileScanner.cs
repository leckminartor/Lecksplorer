namespace Lecksplorer.Core.Services;

public static class FileScanner
{
    public static readonly string[] Extensions =
    {
        ".mp3", ".m4a", ".mp4", ".aac", ".wav", ".aiff", ".aif", ".flac",
        ".ogg", ".oga", ".wma", ".asf", ".alac"
    };

    public static bool IsAudioFile(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Expand files and folders into a de-duplicated audio file list.</summary>
    public static List<string> Expand(IEnumerable<string> inputs, bool recurse)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddFile(string file)
        {
            if (!IsAudioFile(file)) return;
            string full;
            try { full = Path.GetFullPath(file); }
            catch { return; }
            if (seen.Add(full)) result.Add(full);
        }

        foreach (var input in inputs)
        {
            if (string.IsNullOrWhiteSpace(input)) continue;
            try
            {
                if (File.Exists(input))
                {
                    AddFile(input);
                }
                else if (Directory.Exists(input))
                {
                    var option = recurse ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                    foreach (var file in Directory.EnumerateFiles(input, "*", option))
                        AddFile(file);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        return result;
    }

    public static string FilterText =>
        "Audio files|*.mp3;*.m4a;*.mp4;*.aac;*.wav;*.aiff;*.aif;*.flac;*.ogg;*.oga;*.wma;*.asf|All files|*.*";
}
