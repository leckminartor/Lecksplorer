using System.Text;
using Lecksplorer.Core.Models;

namespace Lecksplorer.Core.Services;

public static class CsvExporter
{
    public static void Export(IEnumerable<Track> tracks, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Artist,Title,Album,Year,Genre,BPM,Key,Duration,Status,Path");
        foreach (var t in tracks)
        {
            sb.Append(Csv(t.Artist)).Append(',')
              .Append(Csv(t.Title)).Append(',')
              .Append(Csv(t.Album)).Append(',')
              .Append(t.Year == 0 ? "" : t.Year.ToString()).Append(',')
              .Append(Csv(t.Genre)).Append(',')
              .Append(t.Bpm is null ? "" : Math.Round(t.Bpm.Value).ToString()).Append(',')
              .Append(Csv(t.Key)).Append(',')
              .Append(Csv(t.DurationText)).Append(',')
              .Append(Csv(t.Status)).Append(',')
              .Append(Csv(t.Path)).AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Csv(string? value)
    {
        value ??= string.Empty;
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}
