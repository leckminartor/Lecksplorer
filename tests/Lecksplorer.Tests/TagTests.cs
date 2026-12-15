using Lecksplorer.Core.Models;
using Lecksplorer.Core.Settings;
using Lecksplorer.Tags;

namespace Lecksplorer.Tests;

public class TagTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lecksplorer-tests-" + Guid.NewGuid().ToString("N"));

    public TagTests() => Directory.CreateDirectory(_dir);

    private static string? Ffmpeg => Lecksplorer.Analysis.FfmpegDecoder.FindFfmpeg();

    [Theory]
    [InlineData("mp3", "libmp3lame", "Am")]
    [InlineData("flac", "flac", "Am")]
    [InlineData("ogg", "libvorbis", "Am")]
    [InlineData("m4a", "aac", "Am")]
    [InlineData("m4a", "alac", "Am")]
    [InlineData("wav", "pcm_s16le", "Am")]
    [InlineData("aiff", "pcm_s16be", "Am")]
    [InlineData("wma", "wmav2", "Am")]
    public void Tag_Roundtrip_For_Common_Formats(string extension, string codec, string key)
    {
        if (Ffmpeg is null) return;
        var path = Path.Combine(_dir, "tone." + extension);
        CreateTone(path, codec);

        var options = new TagWriteOptions(true, true, false, CommentMode.None, true, true,
            Id3VersionChoice.V24, true, false);
        TagService.Write(path, 128, key, options);

        var info = TagService.Read(path);
        Assert.Equal(128, info.Bpm);
        Assert.Equal(key, info.Key);
    }

    [Fact]
    public void Tag_Writer_Preserves_Existing_Comment_And_Artist()
    {
        if (Ffmpeg is null) return;
        var path = Path.Combine(_dir, "comment.mp3");
        CreateTone(path, "libmp3lame");

        using (var file = TagLib.File.Create(path))
        {
            file.Tag.Performers = new[] { "Test Artist" };
            file.Tag.Title = "Test Title";
            file.Tag.Comment = "Original comment";
            file.Save();
        }

        var options = new TagWriteOptions(true, true, true, CommentMode.InFront, true, true,
            Id3VersionChoice.Auto, true, false);
        TagService.Write(path, 100, "Cm", options);

        var info = TagService.Read(path);
        Assert.Equal("Test Artist", info.Artist);
        Assert.Equal("Test Title", info.Title);
        Assert.StartsWith("Cm", info.Comment);
        Assert.Contains("Original comment", info.Comment);
        Assert.Equal(100, info.Bpm);
        Assert.Equal("Cm", info.Key);
    }

    [Fact]
    public void Read_Only_File_Is_Updated_And_Attribute_Is_Restored()
    {
        if (Ffmpeg is null) return;
        var path = Path.Combine(_dir, "readonly.mp3");
        CreateTone(path, "libmp3lame");
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        try
        {
            var options = new TagWriteOptions(true, true, false, CommentMode.None, true, true,
                Id3VersionChoice.Auto, true, false);
            TagService.Write(path, 111, "Dm", options);
            Assert.Equal(111, TagService.Read(path).Bpm);
            Assert.True(File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    private static void CreateTone(string path, string codec)
    {
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = Ffmpeg!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var arg in new[] { "-hide_banner", "-loglevel", "error", "-y", "-f", "lavfi",
                     "-i", "sine=frequency=440:duration=2:sample_rate=44100", "-ac", "2", "-c:a", codec, path })
            start.ArgumentList.Add(arg);
        using var p = System.Diagnostics.Process.Start(start)!;
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, err);
    }

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_dir))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            Directory.Delete(_dir, true);
        }
        catch { }
    }
}
