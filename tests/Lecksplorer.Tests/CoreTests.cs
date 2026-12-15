using Lecksplorer.Core.Models;
using Lecksplorer.Core.Services;

namespace Lecksplorer.Tests;

public class CoreTests
{
    [Fact]
    public void Csv_Exporter_Escapes_And_Writes_Header()
    {
        var path = Path.Combine(Path.GetTempPath(), "lecksplorer-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            var track = new Track
            {
                Path = @"C:\Music\a,b.mp3",
                Artist = "AC/DC",
                Title = "Quote \" and, comma",
                Bpm = 128.4,
                Key = "Am",
                Duration = TimeSpan.FromSeconds(185),
                Status = "Done"
            };
            CsvExporter.Export(new[] { track }, path);
            var text = File.ReadAllText(path);
            Assert.Contains("Artist,Title", text);
            Assert.Contains("\"Quote \"\" and, comma\"", text);
            Assert.Contains("\"C:\\Music\\a,b.mp3\"", text);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void File_Scanner_Filters_Unsupported_Files()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lecksplorer-scan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "song.mp3"), "");
            File.WriteAllText(Path.Combine(dir, "cover.jpg"), "");
            var files = FileScanner.Expand(new[] { dir }, recurse: true);
            Assert.Single(files);
            Assert.EndsWith("song.mp3", files[0]);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
