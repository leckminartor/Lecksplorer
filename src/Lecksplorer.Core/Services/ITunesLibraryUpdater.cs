using System.Xml.Linq;

namespace Lecksplorer.Core.Services;

/// <summary>Updates BPM values in an iTunes "iTunes Music Library.xml" file.</summary>
public static class ITunesLibraryUpdater
{
    public static string DefaultLibraryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        "iTunes", "iTunes Music Library.xml");

    /// <summary>Returns the number of updated tracks. The original file is backed up once.</summary>
    public static int UpdateBpm(string libraryPath, IReadOnlyDictionary<string, double> bpmByPath)
    {
        if (!File.Exists(libraryPath)) throw new FileNotFoundException("iTunes library not found.", libraryPath);

        var doc = XDocument.Load(libraryPath, LoadOptions.PreserveWhitespace);
        var root = doc.Root?.Element("dict");
        if (root is null) throw new InvalidDataException("Unexpected iTunes library format.");

        var tracksDict = FindDictValue(root, "Tracks");
        if (tracksDict is null) return 0;

        var updated = 0;
        foreach (var track in tracksDict.Elements("dict"))
        {
            var location = FindStringValue(track, "Location");
            if (string.IsNullOrWhiteSpace(location)) continue;

            var local = LocationToPath(location);
            if (local is null || !bpmByPath.TryGetValue(local, out var bpm)) continue;

            SetIntegerValue(track, "BPM", (int)Math.Round(bpm));
            updated++;
        }

        if (updated == 0) return 0;
        if (!File.Exists(libraryPath + ".lecksplorer.bak"))
            File.Copy(libraryPath, libraryPath + ".lecksplorer.bak", overwrite: false);

        var temp = libraryPath + ".lecksplorer.tmp";
        doc.Save(temp);
        File.Move(temp, libraryPath, overwrite: true);
        return updated;
    }

    private static XElement? FindDictValue(XElement dict, string keyName)
    {
        XElement? pending = null;
        foreach (var el in dict.Elements())
        {
            if (el.Name == "key")
            {
                pending = el;
                continue;
            }
            if (pending is not null)
            {
                if (pending.Value == keyName && el.Name == "dict") return el;
                pending = null;
            }
        }
        return null;
    }

    private static string? FindStringValue(XElement dict, string keyName)
    {
        XElement? pending = null;
        foreach (var el in dict.Elements())
        {
            if (el.Name == "key")
            {
                pending = el;
                continue;
            }
            if (pending is not null)
            {
                if (pending.Value == keyName) return el.Value;
                pending = null;
            }
        }
        return null;
    }

    private static void SetIntegerValue(XElement dict, string keyName, int value)
    {
        XElement? pending = null;
        foreach (var el in dict.Elements())
        {
            if (el.Name == "key")
            {
                pending = el;
                continue;
            }
            if (pending is not null)
            {
                if (pending.Value == keyName)
                {
                    el.Name = "integer";
                    el.Value = value.ToString();
                    return;
                }
                pending = null;
            }
        }
        dict.Add(new XElement("key", keyName), new XElement("integer", value));
    }

    private static string? LocationToPath(string location)
    {
        try
        {
            var uri = new Uri(location.Replace("file://localhost/", "file:///"));
            var path = Uri.UnescapeDataString(uri.LocalPath);
            return Path.GetFullPath(path);
        }
        catch
        {
            return null;
        }
    }
}
